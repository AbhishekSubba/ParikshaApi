using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Services;
using Pariksha.Domain.Messaging;

namespace Pariksha.Application.Tests;

public sealed class MessagingWorkerTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);
    private static readonly Guid SecondCampaignId = Guid.Parse("00000000-0000-7000-8000-000000000f12");
    private static readonly Guid ThirdCampaignId = Guid.Parse("00000000-0000-7000-8000-000000000f13");
    private static readonly Guid FourthCampaignId = Guid.Parse("00000000-0000-7000-8000-000000000f14");

    private readonly IMessagingRepository _messages = Substitute.For<IMessagingRepository>();
    private readonly IWhatsAppProvider _provider = Substitute.For<IWhatsAppProvider>();
    private readonly FakeClock _clock = new();

    private MessagingWorker Worker(MessagingSettings? settings = null) =>
        new(_messages, _provider, _clock, settings ?? new MessagingSettings(), NullLogger<MessagingWorker>.Instance);

    // ---- Starting campaigns ----

    private void StartAnswers(Guid campaignId, string code) =>
        _messages.StartCampaignAsync(TestData.TenantId, campaignId, Today, Arg.Any<CancellationToken>())
            .Returns(new CampaignStartRecord { Code = code, Queued = 40, Skipped = 2 });

    [Fact]
    public async Task A_campaign_that_is_due_starts()
    {
        StartAnswers(MessagingTestData.CampaignId, "ok");

        var started = await Worker().StartCampaignAsync(TestData.TenantId, MessagingTestData.CampaignId, CancellationToken.None);

        Assert.True(started);
    }

    [Theory]
    [InlineData("NOT_DUE")]
    [InlineData("TEMPLATE_IN_REVIEW")]
    [InlineData("TEMPLATE_UNAVAILABLE")]
    public async Task A_campaign_that_cannot_start_now_does_not(string code)
    {
        StartAnswers(MessagingTestData.CampaignId, code);

        var started = await Worker().StartCampaignAsync(TestData.TenantId, MessagingTestData.CampaignId, CancellationToken.None);

        Assert.False(started);
    }

    [Fact]
    public async Task The_day_a_campaign_starts_on_is_the_day_in_india()
    {
        // 20:00 UTC on the 5th is 01:30 on the 6th in India.
        _clock.UtcNow = new DateTimeOffset(2026, 12, 5, 20, 0, 0, TimeSpan.Zero);
        _messages.StartCampaignAsync(TestData.TenantId, MessagingTestData.CampaignId, new DateOnly(2026, 12, 6), Arg.Any<CancellationToken>())
            .Returns(new CampaignStartRecord { Code = "ok" });

        var started = await Worker().StartCampaignAsync(TestData.TenantId, MessagingTestData.CampaignId, CancellationToken.None);

        Assert.True(started);
    }

    [Fact]
    public async Task One_broken_campaign_does_not_hold_up_the_others()
    {
        IReadOnlyList<DueCampaignRecord> due =
        [
            new DueCampaignRecord { TenantId = TestData.TenantId, Id = MessagingTestData.CampaignId },
            new DueCampaignRecord { TenantId = TestData.TenantId, Id = SecondCampaignId },
            new DueCampaignRecord { TenantId = TestData.TenantId, Id = ThirdCampaignId },
            new DueCampaignRecord { TenantId = TestData.TenantId, Id = FourthCampaignId },
        ];
        _messages.ListDueCampaignsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(due);
        StartAnswers(MessagingTestData.CampaignId, "ok");
        _messages.StartCampaignAsync(TestData.TenantId, SecondCampaignId, Today, Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("boom"));
        StartAnswers(ThirdCampaignId, "NOT_DUE");
        StartAnswers(FourthCampaignId, "ok");

        var started = await Worker().StartDueCampaignsAsync(CancellationToken.None);

        Assert.Equal(2, started);
    }

    [Fact]
    public async Task With_no_campaign_due_nothing_starts()
    {
        IReadOnlyList<DueCampaignRecord> none = [];
        _messages.ListDueCampaignsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(none);

        Assert.Equal(0, await Worker().StartDueCampaignsAsync(CancellationToken.None));
    }

    // ---- Sending the queue ----

    private void QueueHolds(params ClaimedMessageRecord[] messages)
    {
        IReadOnlyList<ClaimedMessageRecord> batch = messages;
        IReadOnlyList<ClaimedMessageRecord> none = [];
        _messages.ClaimMessagesAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(batch, none);
    }

    private void ProviderAnswers(WhatsAppSendResult result) =>
        _provider.SendAsync(Arg.Any<OutgoingWhatsAppMessage>(), Arg.Any<CancellationToken>()).Returns(result);

    private Task WasFinished(string outcome, string? providerId, string? error, DateTimeOffset? retryAt, Guid? id = null) =>
        _messages.Received(1).FinishMessageAsync(
            id ?? MessagingTestData.MessageId,
            outcome,
            Arg.Is<string?>(value => value == providerId),
            Arg.Is<string?>(value => value == error),
            Arg.Is<DateTimeOffset?>(value => value == retryAt),
            Arg.Any<CancellationToken>());

    [Fact]
    public async Task An_empty_queue_sends_nothing()
    {
        IReadOnlyList<ClaimedMessageRecord> none = [];
        _messages.ClaimMessagesAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(none);

        var handled = await Worker().DispatchAsync(CancellationToken.None);

        Assert.Equal(0, handled);
        await _provider.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
    }

    [Fact]
    public async Task A_message_the_provider_takes_is_written_down_as_sent()
    {
        QueueHolds(MessagingTestData.Claimed());
        ProviderAnswers(WhatsAppSendResult.Sent("wamid.1"));

        var handled = await Worker().DispatchAsync(CancellationToken.None);

        Assert.Equal(1, handled);
        await WasFinished("sent", "wamid.1", null, null);
    }

    [Fact]
    public async Task The_provider_gets_the_filled_in_text_the_phone_and_the_values()
    {
        QueueHolds(MessagingTestData.Claimed());
        ProviderAnswers(WhatsAppSendResult.Sent("wamid.1"));

        await Worker().DispatchAsync(CancellationToken.None);

        await _provider.Received(1).SendAsync(
            Arg.Is<OutgoingWhatsAppMessage>(message =>
                message.MessageId == MessagingTestData.MessageId
                && message.TenantId == TestData.TenantId
                && message.ToPhone == "9876543210"
                && message.Body == "Hello Rahul Verma, your fee is due."
                && message.TemplateName == "Fee reminder"
                && message.ProviderTemplateId == "fake-1-a-abc"
                && message.Variables["Student name"] == "Rahul Verma"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_message_the_provider_says_reached_the_phone_is_written_down_as_delivered()
    {
        QueueHolds(MessagingTestData.Claimed());
        ProviderAnswers(WhatsAppSendResult.Delivered("wamid.2"));

        await Worker().DispatchAsync(CancellationToken.None);

        await WasFinished("delivered", "wamid.2", null, null);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 5)]
    [InlineData(3, 15)]
    [InlineData(4, 60)]
    public async Task A_message_the_provider_could_not_take_for_now_is_tried_again_later(int attempts, int minutes)
    {
        QueueHolds(MessagingTestData.Claimed(attempts));
        ProviderAnswers(WhatsAppSendResult.Temporary("WhatsApp is busy."));

        await Worker().DispatchAsync(CancellationToken.None);

        await WasFinished("retry", null, "WhatsApp is busy.", _clock.UtcNow.AddMinutes(minutes));
    }

    [Fact]
    public async Task A_message_that_keeps_failing_is_given_up_after_the_fifth_try()
    {
        QueueHolds(MessagingTestData.Claimed(attempts: 5));
        ProviderAnswers(WhatsAppSendResult.Temporary("WhatsApp is busy."));

        await Worker().DispatchAsync(CancellationToken.None);

        await WasFinished("failed", null, "WhatsApp is busy.", null);
    }

    [Fact]
    public async Task The_number_of_tries_comes_from_the_settings()
    {
        QueueHolds(MessagingTestData.Claimed(attempts: 2));
        ProviderAnswers(WhatsAppSendResult.Temporary("WhatsApp is busy."));

        await Worker(new MessagingSettings { MaxAttempts = 2 }).DispatchAsync(CancellationToken.None);

        await WasFinished("failed", null, "WhatsApp is busy.", null);
    }

    [Fact]
    public async Task A_message_the_provider_will_never_take_is_given_up_at_once()
    {
        QueueHolds(MessagingTestData.Claimed(attempts: 1));
        ProviderAnswers(WhatsAppSendResult.Permanent("This number is not on WhatsApp."));

        await Worker().DispatchAsync(CancellationToken.None);

        await WasFinished("failed", null, "This number is not on WhatsApp.", null);
    }

    [Fact]
    public async Task A_provider_that_crashes_counts_as_a_failure_for_now_and_does_not_stop_the_run()
    {
        QueueHolds(MessagingTestData.Claimed());
        _provider.SendAsync(Arg.Any<OutgoingWhatsAppMessage>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("connection reset"));

        var handled = await Worker().DispatchAsync(CancellationToken.None);

        Assert.Equal(1, handled);
        await WasFinished("retry", null, "The provider failed unexpectedly.", _clock.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task Every_message_of_a_batch_is_sent_even_when_they_go_out_together()
    {
        var ids = Enumerable.Range(1, 6).Select(number => Guid.Parse($"00000000-0000-7000-8000-0000000001{number:00}")).ToArray();
        QueueHolds(ids.Select(id => MessagingTestData.Claimed(id: id)).ToArray());
        ProviderAnswers(WhatsAppSendResult.Sent("wamid.9"));

        var handled = await Worker(new MessagingSettings { Concurrency = 4 }).DispatchAsync(CancellationToken.None);

        Assert.Equal(6, handled);
        await _messages.ReceivedWithAnyArgs(6).FinishMessageAsync(default, default!, default, default, default, default);
        foreach (var id in ids)
        {
            await WasFinished("sent", "wamid.9", null, null, id);
        }
    }

    [Fact]
    public async Task One_run_sends_no_more_than_its_limit()
    {
        _messages.ClaimMessagesAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                IReadOnlyList<ClaimedMessageRecord> batch = Enumerable.Range(0, call.ArgAt<int>(0))
                    .Select(_ => MessagingTestData.Claimed(id: Guid.CreateVersion7()))
                    .ToArray();
                return batch;
            });
        ProviderAnswers(WhatsAppSendResult.Sent("wamid.9"));

        var handled = await Worker(new MessagingSettings { BatchSize = 2, MaxMessagesPerRun = 5 }).DispatchAsync(CancellationToken.None);

        Assert.Equal(5, handled);
        await _messages.Received(2).ClaimMessagesAsync(2, Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _messages.Received(1).ClaimMessagesAsync(1, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_run_keeps_taking_batches_until_the_queue_is_empty()
    {
        IReadOnlyList<ClaimedMessageRecord> first = [MessagingTestData.Claimed(id: Guid.CreateVersion7()), MessagingTestData.Claimed(id: Guid.CreateVersion7())];
        IReadOnlyList<ClaimedMessageRecord> second = [MessagingTestData.Claimed(id: Guid.CreateVersion7())];
        IReadOnlyList<ClaimedMessageRecord> none = [];
        _messages.ClaimMessagesAsync(Arg.Any<int>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(first, second, none);
        ProviderAnswers(WhatsAppSendResult.Sent("wamid.9"));

        var handled = await Worker().DispatchAsync(CancellationToken.None);

        Assert.Equal(3, handled);
    }

    // ---- Clearing up ----

    [Fact]
    public async Task Messages_a_stopped_worker_left_behind_are_put_back_using_the_settings()
    {
        _messages.UnlockStaleMessagesAsync(7, 3, Arg.Any<CancellationToken>()).Returns(2);

        var changed = await Worker(new MessagingSettings { StaleMinutes = 7, MaxAttempts = 3 }).UnlockStaleAsync(CancellationToken.None);

        Assert.Equal(2, changed);
    }

    // ---- Templates waiting for WhatsApp ----

    private static PendingTemplateRecord Pending(string? providerId = null, Guid? id = null) => new()
    {
        TenantId = TestData.TenantId,
        Id = id ?? MessagingTestData.TemplateId,
        Name = "Fee reminder",
        Body = MessagingTestData.TemplateBody,
        ProviderTemplateId = providerId,
        SubmittedAt = new DateTimeOffset(2026, 12, 5, 9, 0, 0, TimeSpan.Zero),
    };

    private void WaitingTemplates(params PendingTemplateRecord[] templates)
    {
        IReadOnlyList<PendingTemplateRecord> list = templates;
        _messages.ListPendingTemplatesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(list);
    }

    private void WhatsAppTakesTemplates(string providerId = "fake-1-a-abc")
    {
        Result<string> accepted = providerId;
        _provider.SubmitTemplateAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(accepted);
        _messages.SetTemplateProviderIdAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<string>(), providerId, Arg.Any<CancellationToken>()).Returns(true);
    }

    private void WhatsAppAnswers(WhatsAppReviewStatus status, string? reason = null, string providerId = "fake-1-a-abc")
    {
        Result<WhatsAppTemplateReview> review = new WhatsAppTemplateReview(status, reason);
        _provider.GetTemplateReviewAsync(providerId, Arg.Any<CancellationToken>()).Returns(review);
    }

    [Fact]
    public async Task A_new_template_is_sent_to_whatsapp_and_its_approval_is_written_down()
    {
        WaitingTemplates(Pending());
        WhatsAppTakesTemplates();
        WhatsAppAnswers(WhatsAppReviewStatus.Approved);
        _messages.ReviewTemplateAsync(TestData.TenantId, MessagingTestData.TemplateId, "fake-1-a-abc", "approved", Arg.Is<string?>(reason => reason == null), Arg.Any<CancellationToken>())
            .Returns(true);

        var answered = await Worker().SyncTemplateReviewsAsync(CancellationToken.None);

        Assert.Equal(1, answered);
        await _provider.Received(1).SubmitTemplateAsync(
            "Fee reminder",
            MessagingTestData.TemplateBody,
            Arg.Is<IReadOnlyList<string>>(variables => variables.SequenceEqual(new[] { "Student name", "Amount", "Due date" })),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_rejected_template_is_written_down_with_the_reason()
    {
        WaitingTemplates(Pending("fake-1-a-abc"));
        WhatsAppAnswers(WhatsAppReviewStatus.Rejected, "WhatsApp does not allow templates that promise results.");
        _messages.ReviewTemplateAsync(TestData.TenantId, MessagingTestData.TemplateId, "fake-1-a-abc", "rejected", "WhatsApp does not allow templates that promise results.", Arg.Any<CancellationToken>())
            .Returns(true);

        var answered = await Worker().SyncTemplateReviewsAsync(CancellationToken.None);

        Assert.Equal(1, answered);
    }

    [Fact]
    public async Task A_template_that_already_has_an_id_is_not_sent_again()
    {
        WaitingTemplates(Pending("fake-1-a-abc"));
        WhatsAppAnswers(WhatsAppReviewStatus.Approved);
        _messages.ReviewTemplateAsync(TestData.TenantId, MessagingTestData.TemplateId, "fake-1-a-abc", "approved", Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        await Worker().SyncTemplateReviewsAsync(CancellationToken.None);

        await _provider.DidNotReceiveWithAnyArgs().SubmitTemplateAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task A_template_whatsapp_has_not_answered_about_stays_as_it_is()
    {
        WaitingTemplates(Pending("fake-1-a-abc"));
        WhatsAppAnswers(WhatsAppReviewStatus.Pending);

        var answered = await Worker().SyncTemplateReviewsAsync(CancellationToken.None);

        Assert.Equal(0, answered);
        await _messages.DidNotReceiveWithAnyArgs().ReviewTemplateAsync(default, default, default!, default!, default, default);
    }

    [Fact]
    public async Task A_template_whatsapp_would_not_take_is_tried_again_at_the_next_run()
    {
        WaitingTemplates(Pending());
        Result<string> refused = Errors.WhatsAppFailed("WhatsApp is down.");
        _provider.SubmitTemplateAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(refused);

        var answered = await Worker().SyncTemplateReviewsAsync(CancellationToken.None);

        Assert.Equal(0, answered);
        await _messages.DidNotReceiveWithAnyArgs().SetTemplateProviderIdAsync(default, default, default!, default!, default);
        await _provider.DidNotReceiveWithAnyArgs().GetTemplateReviewAsync(default!, default);
    }

    [Fact]
    public async Task A_template_changed_while_it_was_on_its_way_is_not_asked_about()
    {
        WaitingTemplates(Pending());
        Result<string> accepted = "fake-1-a-abc";
        _provider.SubmitTemplateAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns(accepted);
        _messages.SetTemplateProviderIdAsync(TestData.TenantId, MessagingTestData.TemplateId, Arg.Any<string>(), "fake-1-a-abc", Arg.Any<CancellationToken>())
            .Returns(false);

        var answered = await Worker().SyncTemplateReviewsAsync(CancellationToken.None);

        Assert.Equal(0, answered);
        await _provider.DidNotReceiveWithAnyArgs().GetTemplateReviewAsync(default!, default);
    }

    [Fact]
    public async Task When_whatsapp_cannot_be_asked_nothing_changes()
    {
        WaitingTemplates(Pending("fake-1-a-abc"));
        Result<WhatsAppTemplateReview> failed = Errors.WhatsAppFailed("WhatsApp is down.");
        _provider.GetTemplateReviewAsync("fake-1-a-abc", Arg.Any<CancellationToken>()).Returns(failed);

        var answered = await Worker().SyncTemplateReviewsAsync(CancellationToken.None);

        Assert.Equal(0, answered);
        await _messages.DidNotReceiveWithAnyArgs().ReviewTemplateAsync(default, default, default!, default!, default, default);
    }

    [Fact]
    public async Task An_answer_about_an_older_text_of_the_template_is_not_counted()
    {
        WaitingTemplates(Pending("fake-1-a-abc"));
        WhatsAppAnswers(WhatsAppReviewStatus.Approved);
        _messages.ReviewTemplateAsync(TestData.TenantId, MessagingTestData.TemplateId, "fake-1-a-abc", "approved", Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var answered = await Worker().SyncTemplateReviewsAsync(CancellationToken.None);

        Assert.Equal(0, answered);
    }

    [Fact]
    public async Task One_template_that_breaks_does_not_stop_the_others()
    {
        var secondId = Guid.Parse("00000000-0000-7000-8000-000000000f22");
        WaitingTemplates(Pending(id: MessagingTestData.TemplateId), Pending("fake-2-a-def", secondId));
        _provider.SubmitTemplateAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("connection reset"));
        WhatsAppAnswers(WhatsAppReviewStatus.Approved, providerId: "fake-2-a-def");
        _messages.ReviewTemplateAsync(TestData.TenantId, secondId, "fake-2-a-def", "approved", Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var answered = await Worker().SyncTemplateReviewsAsync(CancellationToken.None);

        Assert.Equal(1, answered);
    }
}
