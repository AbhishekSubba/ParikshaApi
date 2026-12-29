using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Messaging;

namespace Pariksha.Application.Tests;

public sealed class WhatsAppServiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);
    private static readonly string[] FeeVariables = ["Student name", "Amount", "Due date"];

    private readonly IMessagingRepository _messages = Substitute.For<IMessagingRepository>();
    private readonly IMessagingScheduler _scheduler = Substitute.For<IMessagingScheduler>();
    private readonly FakeClock _clock = new();

    private WhatsAppService Service(bool withTenant = true) => new(
        _messages,
        _scheduler,
        CrmTestData.SignedIn(TestData.AdminId, withTenant ? TestData.TenantId : null),
        _clock,
        new SaveTemplateRequestValidator(),
        new CreateCampaignRequestValidator());

    private static SaveTemplateRequest TemplateRequest() => new() { Name = "Fee reminder", Body = MessagingTestData.TemplateBody };

    private static CreateCampaignRequest CampaignRequest(string when = CampaignTimings.Now, string? scheduledAt = null, string audience = AudienceKeys.OverdueFees) => new()
    {
        Name = "Fee reminder for overdue students",
        TemplateId = MessagingTestData.TemplateId,
        Audience = audience,
        When = when,
        ScheduledAt = scheduledAt,
    };

    private void TemplateIsSaved(TemplateRecord template) =>
        _messages.GetTemplateAsync(TestData.TenantId, MessagingTestData.TemplateId, Arg.Any<CancellationToken>()).Returns(template);

    private void CampaignIsSaved(CampaignRecord campaign) =>
        _messages.GetCampaignAsync(TestData.TenantId, MessagingTestData.CampaignId, Arg.Any<CancellationToken>()).Returns(campaign);

    private void CampaignCreateAnswers(string code, Guid? id = null) =>
        _messages.CreateCampaignAsync(
                TestData.TenantId,
                TestData.AdminId,
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<DateTimeOffset?>(),
                Today,
                Arg.Any<CancellationToken>())
            .Returns(new CampaignCreateRecord { Code = code, Id = id, Recipients = 40 });

    // ---- The WhatsApp screen ----

    [Fact]
    public async Task The_overview_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).GetOverviewAsync(CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task The_overview_has_the_templates_the_campaigns_and_the_groups()
    {
        IReadOnlyList<TemplateRecord> templates =
        [
            MessagingTestData.Template(),
            MessagingTestData.Template(TemplateStatuses.Rejected, "WhatsApp does not allow templates that promise results."),
        ];
        IReadOnlyList<CampaignRecord> campaigns = [MessagingTestData.Campaign(CampaignStatuses.Sending)];
        IReadOnlyList<AudienceRecord> audiences =
        [
            new AudienceRecord { Key = AudienceKeys.OverdueFees, Recipients = 12, Skipped = 2 },
            new AudienceRecord { Key = AudienceKeys.ForBatch(CrmTestData.BatchId), Name = "JEE 2027 · Kota", Recipients = 55, Skipped = 1 },
        ];
        _messages.ListTemplatesAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(templates);
        _messages.ListCampaignsAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(campaigns);
        _messages.ListAudiencesAsync(TestData.TenantId, Today, Arg.Any<CancellationToken>()).Returns(audiences);

        var result = await Service().GetOverviewAsync(CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Templates.Count);
        Assert.Single(result.Value.Campaigns);
        Assert.Equal(new[] { "overdue-fees", $"batch:{CrmTestData.BatchId:D}" }, result.Value.Audiences.Select(audience => audience.Key).ToArray());
        Assert.Equal("JEE 2027 · Kota", result.Value.Audiences[1].Name);
        Assert.Equal(12, result.Value.Audiences[0].Recipients);
        Assert.Equal(2, result.Value.Audiences[0].Skipped);
    }

    [Fact]
    public async Task A_rejected_template_shows_why_and_an_approved_one_shows_nothing()
    {
        IReadOnlyList<TemplateRecord> templates =
        [
            MessagingTestData.Template(TemplateStatuses.Rejected, "WhatsApp does not allow templates that promise results."),
            MessagingTestData.Template(TemplateStatuses.Approved, "left over from an earlier no"),
        ];
        _messages.ListTemplatesAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(templates);

        var result = await Service().GetOverviewAsync(CancellationToken.None);

        Assert.Equal("WhatsApp does not allow templates that promise results.", result.Value.Templates[0].RejectionReason);
        Assert.Null(result.Value.Templates[1].RejectionReason);
    }

    [Fact]
    public async Task A_campaign_that_has_gone_out_shows_its_numbers_and_a_draft_shows_none()
    {
        IReadOnlyList<CampaignRecord> campaigns =
        [
            MessagingTestData.Campaign(CampaignStatuses.Sending),
            MessagingTestData.Campaign(CampaignStatuses.Sent),
            MessagingTestData.Campaign(CampaignStatuses.Scheduled),
            MessagingTestData.Campaign(CampaignStatuses.Draft),
        ];
        _messages.ListCampaignsAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(campaigns);

        var result = await Service().GetOverviewAsync(CancellationToken.None);

        var shown = result.Value.Campaigns;
        Assert.Equal(new[] { "sent", "sent", "scheduled", "draft" }, shown.Select(campaign => campaign.Status).ToArray());

        Assert.Equal(30, shown[0].Delivered);
        Assert.Equal(20, shown[0].Read);
        Assert.Equal(5, shown[0].Replied);
        Assert.Equal(38, shown[0].Sent);
        Assert.Equal(2, shown[0].Failed);
        Assert.Equal(3, shown[0].Skipped);
        Assert.Equal(40, shown[0].Recipients);

        Assert.Null(shown[2].Delivered);
        Assert.Null(shown[3].Read);
        Assert.Null(shown[3].Sent);
        Assert.Equal(40, shown[3].Recipients);
    }

    // ---- Templates ----

    [Fact]
    public async Task Creating_a_template_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).CreateTemplateAsync(TemplateRequest(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task A_new_template_is_saved_with_its_variables_and_waits_for_whatsapp()
    {
        _messages.CreateTemplateAsync(
                TestData.TenantId,
                TestData.AdminId,
                "Fee reminder",
                MessagingTestData.TemplateBody,
                Arg.Is<IReadOnlyList<string>>(variables => variables.SequenceEqual(FeeVariables)),
                Arg.Any<CancellationToken>())
            .Returns(new TemplateWriteRecord { Code = "ok", Id = MessagingTestData.TemplateId });
        TemplateIsSaved(MessagingTestData.Template(TemplateStatuses.InReview));

        var result = await Service().CreateTemplateAsync(
            TemplateRequest() with { Name = "  Fee reminder  ", Body = "  " + MessagingTestData.TemplateBody + "  " },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MessagingTestData.TemplateId, result.Value.Id);
        Assert.Equal("in-review", result.Value.Status);
        Assert.Equal(FeeVariables, result.Value.Variables);
    }

    [Fact]
    public async Task A_template_name_that_is_taken_is_refused()
    {
        _messages.CreateTemplateAsync(
                TestData.TenantId,
                TestData.AdminId,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<CancellationToken>())
            .Returns(new TemplateWriteRecord { Code = "NAME_TAKEN" });

        var result = await Service().CreateTemplateAsync(TemplateRequest(), CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("name", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task A_template_with_a_variable_we_cannot_fill_is_not_saved()
    {
        var result = await Service().CreateTemplateAsync(
            TemplateRequest() with { Body = "Hello [Student name], your [Colour] fee is due on [Due date]." },
            CancellationToken.None);

        Assert.Contains("body", result.Error.Details!.Keys);
        await _messages.DidNotReceiveWithAnyArgs().CreateTemplateAsync(default, default, default!, default!, default!, default);
    }

    [Fact]
    public async Task A_template_cannot_be_saved_when_the_database_answers_something_unexpected()
    {
        _messages.CreateTemplateAsync(
                TestData.TenantId,
                TestData.AdminId,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<CancellationToken>())
            .Returns(new TemplateWriteRecord { Code = "SURPRISE" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().CreateTemplateAsync(TemplateRequest(), CancellationToken.None));
    }

    [Fact]
    public async Task Changing_a_template_sends_it_back_for_approval()
    {
        _messages.UpdateTemplateAsync(
                TestData.TenantId,
                MessagingTestData.TemplateId,
                "Fee reminder",
                MessagingTestData.TemplateBody,
                Arg.Is<IReadOnlyList<string>>(variables => variables.SequenceEqual(FeeVariables)),
                Arg.Any<CancellationToken>())
            .Returns(new TemplateWriteRecord { Code = "ok", Id = MessagingTestData.TemplateId });
        TemplateIsSaved(MessagingTestData.Template(TemplateStatuses.InReview));

        var result = await Service().UpdateTemplateAsync(MessagingTestData.TemplateId, TemplateRequest(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("in-review", result.Value.Status);
    }

    [Theory]
    [InlineData("NOT_FOUND", "TEMPLATE_NOT_FOUND")]
    [InlineData("IN_REVIEW", "TEMPLATE_IN_REVIEW")]
    [InlineData("NAME_TAKEN", "VALIDATION_FAILED")]
    public async Task A_template_that_cannot_be_changed_says_why(string code, string expected)
    {
        _messages.UpdateTemplateAsync(
                TestData.TenantId,
                MessagingTestData.TemplateId,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<CancellationToken>())
            .Returns(new TemplateWriteRecord { Code = code });

        var result = await Service().UpdateTemplateAsync(MessagingTestData.TemplateId, TemplateRequest(), CancellationToken.None);

        Assert.Equal(expected, result.Error.Code);
    }

    [Fact]
    public async Task A_changed_template_that_is_not_valid_is_not_sent_to_the_database()
    {
        var result = await Service().UpdateTemplateAsync(MessagingTestData.TemplateId, TemplateRequest() with { Name = "ab" }, CancellationToken.None);

        Assert.Contains("name", result.Error.Details!.Keys);
        await _messages.DidNotReceiveWithAnyArgs().UpdateTemplateAsync(default, default, default!, default!, default!, default);
    }

    // ---- Campaigns ----

    [Fact]
    public async Task Creating_a_campaign_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).CreateCampaignAsync(CampaignRequest(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task A_campaign_for_now_is_saved_and_started_at_once()
    {
        CampaignCreateAnswers("ok", MessagingTestData.CampaignId);
        CampaignIsSaved(MessagingTestData.Campaign(CampaignStatuses.Scheduled));

        var result = await Service().CreateCampaignAsync(CampaignRequest(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MessagingTestData.CampaignId, result.Value.Id);
        _scheduler.Received(1).StartCampaign(TestData.TenantId, MessagingTestData.CampaignId);
        await _messages.Received(1).CreateCampaignAsync(
            TestData.TenantId,
            TestData.AdminId,
            "Fee reminder for overdue students",
            MessagingTestData.TemplateId,
            "overdue-fees",
            "now",
            Arg.Is<DateTimeOffset?>(at => at == null),
            Today,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_draft_is_only_saved()
    {
        CampaignCreateAnswers("ok", MessagingTestData.CampaignId);
        CampaignIsSaved(MessagingTestData.Campaign());

        var result = await Service().CreateCampaignAsync(CampaignRequest(CampaignTimings.Draft), CancellationToken.None);

        Assert.Equal("draft", result.Value.Status);
        _scheduler.DidNotReceiveWithAnyArgs().StartCampaign(default, default);
    }

    [Fact]
    public async Task A_campaign_for_later_waits_for_its_time_which_is_read_as_india_time()
    {
        CampaignCreateAnswers("ok", MessagingTestData.CampaignId);
        CampaignIsSaved(MessagingTestData.Campaign(CampaignStatuses.Scheduled));
        var tenAmInIndia = new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.FromMinutes(330));

        var result = await Service().CreateCampaignAsync(CampaignRequest(CampaignTimings.Later, "2026-12-06T10:00"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _scheduler.DidNotReceiveWithAnyArgs().StartCampaign(default, default);
        await _messages.Received(1).CreateCampaignAsync(
            TestData.TenantId,
            TestData.AdminId,
            Arg.Any<string>(),
            Arg.Any<Guid>(),
            Arg.Any<string>(),
            "later",
            Arg.Is<DateTimeOffset?>(at => at == tenAmInIndia),
            Today,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_campaign_for_later_needs_a_time()
    {
        var result = await Service().CreateCampaignAsync(CampaignRequest(CampaignTimings.Later), CancellationToken.None);

        Assert.Contains("scheduledAt", result.Error.Details!.Keys);
        await _messages.DidNotReceiveWithAnyArgs().CreateCampaignAsync(default, default, default!, default, default!, default!, default, default, default);
    }

    [Fact]
    public async Task A_campaign_for_later_with_a_time_that_is_not_a_time_is_refused()
    {
        var result = await Service().CreateCampaignAsync(CampaignRequest(CampaignTimings.Later, "tomorrow morning"), CancellationToken.None);

        Assert.Contains("scheduledAt", result.Error.Details!.Keys);
    }

    [Theory]
    [InlineData("2026-12-05T15:03")]
    [InlineData("2026-12-05T10:00")]
    [InlineData("2027-07-01T10:00")]
    public async Task A_campaign_for_later_must_be_five_minutes_to_six_months_away(string scheduledAt)
    {
        var result = await Service().CreateCampaignAsync(CampaignRequest(CampaignTimings.Later, scheduledAt), CancellationToken.None);

        Assert.Contains("scheduledAt", result.Error.Details!.Keys);
        await _messages.DidNotReceiveWithAnyArgs().CreateCampaignAsync(default, default, default!, default, default!, default!, default, default, default);
    }

    [Fact]
    public async Task Exactly_five_minutes_ahead_is_allowed()
    {
        CampaignCreateAnswers("ok", MessagingTestData.CampaignId);
        CampaignIsSaved(MessagingTestData.Campaign(CampaignStatuses.Scheduled));

        // The clock is 15:00 in India.
        var result = await Service().CreateCampaignAsync(CampaignRequest(CampaignTimings.Later, "2026-12-05T15:05"), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task A_batch_group_in_capital_letters_is_saved_in_the_form_the_database_checks()
    {
        CampaignCreateAnswers("ok", MessagingTestData.CampaignId);
        CampaignIsSaved(MessagingTestData.Campaign());
        var typed = "  Batch:" + CrmTestData.BatchId.ToString("D").ToUpperInvariant() + " ";

        var result = await Service().CreateCampaignAsync(CampaignRequest(CampaignTimings.Draft, audience: typed), CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _messages.Received(1).CreateCampaignAsync(
            TestData.TenantId,
            TestData.AdminId,
            Arg.Any<string>(),
            Arg.Any<Guid>(),
            $"batch:{CrmTestData.BatchId:D}",
            "draft",
            Arg.Any<DateTimeOffset?>(),
            Today,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_group_that_does_not_exist_is_refused_before_the_database_is_asked()
    {
        var result = await Service().CreateCampaignAsync(CampaignRequest(audience: "everyone"), CancellationToken.None);

        Assert.Contains("audience", result.Error.Details!.Keys);
        await _messages.DidNotReceiveWithAnyArgs().CreateCampaignAsync(default, default, default!, default, default!, default!, default, default, default);
    }

    [Theory]
    [InlineData("TEMPLATE_NOT_FOUND", "TEMPLATE_NOT_FOUND")]
    [InlineData("TEMPLATE_NOT_APPROVED", "TEMPLATE_NOT_APPROVED")]
    [InlineData("AUDIENCE_NOT_FOUND", "VALIDATION_FAILED")]
    [InlineData("NOBODY_OPTED_IN", "VALIDATION_FAILED")]
    public async Task A_campaign_that_cannot_be_made_says_why(string code, string expected)
    {
        CampaignCreateAnswers(code);

        var result = await Service().CreateCampaignAsync(CampaignRequest(), CancellationToken.None);

        Assert.Equal(expected, result.Error.Code);
        _scheduler.DidNotReceiveWithAnyArgs().StartCampaign(default, default);
    }

    [Fact]
    public async Task Nobody_agreed_is_said_on_the_audience_field()
    {
        CampaignCreateAnswers("NOBODY_OPTED_IN");

        var result = await Service().CreateCampaignAsync(CampaignRequest(), CancellationToken.None);

        Assert.Contains("audience", result.Error.Details!.Keys);
    }

    // ---- Sending a draft, cancelling ----

    [Fact]
    public async Task A_draft_is_sent_now()
    {
        _messages.LaunchCampaignAsync(TestData.TenantId, MessagingTestData.CampaignId, Arg.Any<CancellationToken>()).Returns("ok");
        CampaignIsSaved(MessagingTestData.Campaign(CampaignStatuses.Scheduled));

        var result = await Service().LaunchCampaignAsync(MessagingTestData.CampaignId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("scheduled", result.Value.Status);
        _scheduler.Received(1).StartCampaign(TestData.TenantId, MessagingTestData.CampaignId);
    }

    [Theory]
    [InlineData("NOT_FOUND", "CAMPAIGN_NOT_FOUND")]
    [InlineData("NOT_DRAFT", "CAMPAIGN_NOT_DRAFT")]
    [InlineData("TEMPLATE_NOT_APPROVED", "TEMPLATE_NOT_APPROVED")]
    public async Task A_draft_that_cannot_be_sent_says_why(string code, string expected)
    {
        _messages.LaunchCampaignAsync(TestData.TenantId, MessagingTestData.CampaignId, Arg.Any<CancellationToken>()).Returns(code);

        var result = await Service().LaunchCampaignAsync(MessagingTestData.CampaignId, CancellationToken.None);

        Assert.Equal(expected, result.Error.Code);
        _scheduler.DidNotReceiveWithAnyArgs().StartCampaign(default, default);
    }

    [Fact]
    public async Task Sending_a_draft_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).LaunchCampaignAsync(MessagingTestData.CampaignId, CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task A_campaign_can_be_cancelled()
    {
        _messages.CancelCampaignAsync(TestData.TenantId, MessagingTestData.CampaignId, Arg.Any<CancellationToken>())
            .Returns(new CampaignCancelRecord { Code = "ok", Stopped = 12 });

        var result = await Service().CancelCampaignAsync(MessagingTestData.CampaignId, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData("NOT_FOUND", "CAMPAIGN_NOT_FOUND")]
    [InlineData("ALREADY_SENT", "CAMPAIGN_ALREADY_SENT")]
    public async Task A_campaign_that_cannot_be_cancelled_says_why(string code, string expected)
    {
        _messages.CancelCampaignAsync(TestData.TenantId, MessagingTestData.CampaignId, Arg.Any<CancellationToken>())
            .Returns(new CampaignCancelRecord { Code = code });

        var result = await Service().CancelCampaignAsync(MessagingTestData.CampaignId, CancellationToken.None);

        Assert.Equal(expected, result.Error.Code);
    }

    [Fact]
    public async Task Cancelling_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).CancelCampaignAsync(MessagingTestData.CampaignId, CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }
}
