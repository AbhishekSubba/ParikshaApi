using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Services;
using Pariksha.Domain.Messaging;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Tests;

public sealed class WhatsAppWebhookServiceTests
{
    private const string Secret = "platform-secret-for-tests";
    private static readonly DateTimeOffset ReportedAt = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    private readonly IMessagingRepository _messages = Substitute.For<IMessagingRepository>();
    private readonly ITenantRepository _tenants = Substitute.For<ITenantRepository>();
    private readonly FakeClock _clock = new();

    private WhatsAppWebhookService Service(string secret = Secret) => new(
        _messages,
        _tenants,
        _clock,
        new MessagingSettings { WebhookSecret = secret },
        NullLogger<WhatsAppWebhookService>.Instance);

    public WhatsAppWebhookServiceTests()
    {
        _tenants.GetBySlugAsync("kota-classes", Arg.Any<CancellationToken>()).Returns(TestData.ExistingTenant());
        _messages.ApplyDeliveryReportAsync(
                TestData.TenantId, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTimeOffset?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns("ok");
        _messages.ApplyReplyAsync(
                TestData.TenantId, Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTimeOffset?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new ReplyApplyRecord { Code = "ok", OptedOut = false });
    }

    private static string Signed(string body) => WhatsAppSignatures.Sign(body, Secret);

    private static string StatusEvent(string status = "delivered", string providerMessageId = "wamid.1", string at = "2026-12-05T09:00:00Z") =>
        $$"""{"type":"status","providerMessageId":"{{providerMessageId}}","status":"{{status}}","at":"{{at}}"}""";

    private static string ReplyEvent(string text, string from = "9876543210", string id = "evt-1") =>
        $$"""{"type":"reply","id":"{{id}}","from":"{{from}}","text":"{{text}}","at":"2026-12-05T09:00:00Z"}""";

    private static string Body(params string[] events) => $$"""{"events":[{{string.Join(",", events)}}]}""";

    private async Task<Result> Receive(string body, string slug = "kota-classes") =>
        await Service().HandleAsync(slug, body, Signed(body), CancellationToken.None);

    // ---- Who is calling ----

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0123456789abcdef")]
    public async Task A_missing_or_wrong_signature_is_refused_before_anything_is_looked_up(string? signature)
    {
        var body = Body(StatusEvent());

        var result = await Service().HandleAsync("kota-classes", body, signature, CancellationToken.None);

        Assert.Equal("WEBHOOK_SIGNATURE_INVALID", result.Error.Code);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
        await _tenants.DidNotReceiveWithAnyArgs().GetBySlugAsync(default!, default);
        await _messages.DidNotReceiveWithAnyArgs().ApplyDeliveryReportAsync(default, default!, default!, default, default, default);
    }

    [Fact]
    public async Task A_body_changed_after_it_was_signed_is_refused()
    {
        var signed = Body(StatusEvent("delivered"));
        var tampered = Body(StatusEvent("read"));

        var result = await Service().HandleAsync("kota-classes", tampered, Signed(signed), CancellationToken.None);

        Assert.Equal("WEBHOOK_SIGNATURE_INVALID", result.Error.Code);
    }

    [Fact]
    public async Task A_signature_made_with_another_secret_is_refused()
    {
        var body = Body(StatusEvent());

        var result = await Service().HandleAsync("kota-classes", body, WhatsAppSignatures.Sign(body, "someone-elses-secret"), CancellationToken.None);

        Assert.Equal("WEBHOOK_SIGNATURE_INVALID", result.Error.Code);
    }

    [Fact]
    public async Task Without_a_secret_in_the_settings_every_report_is_refused()
    {
        var body = Body(StatusEvent());

        var result = await Service(secret: string.Empty).HandleAsync("kota-classes", body, WhatsAppSignatures.Sign(body, string.Empty), CancellationToken.None);

        Assert.Equal("WEBHOOK_SIGNATURE_INVALID", result.Error.Code);
    }

    [Fact]
    public async Task An_institute_that_does_not_exist_is_not_found()
    {
        _tenants.GetBySlugAsync("nowhere", Arg.Any<CancellationToken>()).Returns(Task.FromResult<Tenant?>(null));

        var result = await Receive(Body(StatusEvent()), "nowhere");

        Assert.Equal("INSTITUTE_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task The_slug_in_the_address_may_be_in_any_case()
    {
        var result = await Receive(Body(StatusEvent()), " Kota-Classes ");

        Assert.True(result.IsSuccess);
    }

    // ---- What is in the body ----

    [Fact]
    public async Task A_body_that_is_not_json_is_refused_with_a_message()
    {
        var result = await Receive("this is not json");

        Assert.Equal("body", Assert.Single(result.Error.Details!).Key);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"events":null}""")]
    [InlineData("""{"events":[]}""")]
    public async Task A_body_without_events_is_accepted_and_does_nothing(string body)
    {
        var result = await Receive(body);

        Assert.True(result.IsSuccess);
        await _messages.DidNotReceiveWithAnyArgs().ApplyDeliveryReportAsync(default, default!, default!, default, default, default);
        await _messages.DidNotReceiveWithAnyArgs().ApplyReplyAsync(default, default, default!, default!, default, default, default);
    }

    [Fact]
    public async Task More_events_than_a_batch_may_hold_are_refused()
    {
        var events = Enumerable.Repeat(StatusEvent(), WhatsAppWebhookService.MaxEvents + 1).ToArray();

        var result = await Receive(Body(events));

        Assert.Equal("events", Assert.Single(result.Error.Details!).Key);
        await _messages.DidNotReceiveWithAnyArgs().ApplyDeliveryReportAsync(default, default!, default!, default, default, default);
    }

    [Fact]
    public async Task A_full_batch_is_accepted()
    {
        var events = Enumerable.Repeat(StatusEvent(), WhatsAppWebhookService.MaxEvents).ToArray();

        var result = await Receive(Body(events));

        Assert.True(result.IsSuccess);
        await _messages.ReceivedWithAnyArgs(WhatsAppWebhookService.MaxEvents).ApplyDeliveryReportAsync(default, default!, default!, default, default, default);
    }

    // ---- Delivery reports ----

    [Theory]
    [InlineData("delivered")]
    [InlineData("read")]
    [InlineData("failed")]
    public async Task A_delivery_report_is_applied_to_the_message(string status)
    {
        var result = await Receive(Body(StatusEvent(status)));

        Assert.True(result.IsSuccess);
        await _messages.Received(1).ApplyDeliveryReportAsync(
            TestData.TenantId,
            "wamid.1",
            status,
            Arg.Is<DateTimeOffset?>(at => at == ReportedAt),
            Arg.Is<string?>(error => error == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_status_word_may_be_in_any_case()
    {
        await Receive(Body(StatusEvent(" READ ")));

        await _messages.Received(1).ApplyDeliveryReportAsync(
            TestData.TenantId, "wamid.1", "read", Arg.Any<DateTimeOffset?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failure_report_passes_the_reason_on()
    {
        var body = Body("""{"type":"status","providerMessageId":"wamid.1","status":"failed","error":"Number not on WhatsApp","at":"2026-12-05T09:00:00Z"}""");

        await Receive(body);

        await _messages.Received(1).ApplyDeliveryReportAsync(
            TestData.TenantId, "wamid.1", "failed", Arg.Any<DateTimeOffset?>(), "Number not on WhatsApp", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_report_without_a_time_gets_the_time_it_arrived()
    {
        var body = Body("""{"type":"status","providerMessageId":"wamid.1","status":"delivered"}""");

        await Receive(body);

        await _messages.Received(1).ApplyDeliveryReportAsync(
            TestData.TenantId, "wamid.1", "delivered", Arg.Is<DateTimeOffset?>(at => at == _clock.UtcNow), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_report_about_a_message_we_do_not_know_is_accepted_and_ignored()
    {
        _messages.ApplyDeliveryReportAsync(
                TestData.TenantId, "wamid.404", Arg.Any<string>(), Arg.Any<DateTimeOffset?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns("UNKNOWN_MESSAGE");

        var result = await Receive(Body(StatusEvent(providerMessageId: "wamid.404")));

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData("exploded")]
    [InlineData("")]
    [InlineData("sent")]
    public async Task A_report_with_a_status_we_do_not_know_is_ignored(string status)
    {
        var result = await Receive(Body(StatusEvent(status)));

        Assert.True(result.IsSuccess);
        await _messages.DidNotReceiveWithAnyArgs().ApplyDeliveryReportAsync(default, default!, default!, default, default, default);
    }

    [Fact]
    public async Task A_report_without_a_message_id_is_ignored()
    {
        var result = await Receive(Body(StatusEvent(providerMessageId: "  ")));

        Assert.True(result.IsSuccess);
        await _messages.DidNotReceiveWithAnyArgs().ApplyDeliveryReportAsync(default, default!, default!, default, default, default);
    }

    [Fact]
    public async Task Every_event_of_a_batch_is_applied()
    {
        var result = await Receive(Body(StatusEvent("delivered", "wamid.1"), StatusEvent("read", "wamid.2"), ReplyEvent("Thanks"), """{"type":"mystery"}"""));

        Assert.True(result.IsSuccess);
        await _messages.ReceivedWithAnyArgs(2).ApplyDeliveryReportAsync(default, default!, default!, default, default, default);
        await _messages.ReceivedWithAnyArgs(1).ApplyReplyAsync(default, default, default!, default!, default, default, default);
    }

    [Fact]
    public async Task A_missing_event_in_the_list_is_skipped()
    {
        var result = await Receive("""{"events":[null,{"type":"status","providerMessageId":"wamid.1","status":"read"}]}""");

        Assert.True(result.IsSuccess);
        await _messages.ReceivedWithAnyArgs(1).ApplyDeliveryReportAsync(default, default!, default!, default, default, default);
    }

    // ---- Replies ----

    [Theory]
    [InlineData("STOP")]
    [InlineData("Stop.")]
    [InlineData("unsubscribe")]
    public async Task A_reply_that_is_a_stop_word_switches_messages_off(string text)
    {
        _messages.ApplyReplyAsync(
                TestData.TenantId, Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTimeOffset?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new ReplyApplyRecord { Code = "ok", OptedOut = true });

        var result = await Receive(Body(ReplyEvent(text)));

        Assert.True(result.IsSuccess);
        await _messages.Received(1).ApplyReplyAsync(
            TestData.TenantId,
            "evt-1",
            "9876543210",
            text,
            Arg.Is<DateTimeOffset?>(at => at == ReportedAt),
            Arg.Is<bool>(stop => stop),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_ordinary_reply_is_kept_and_switches_nothing_off()
    {
        await Receive(Body(ReplyEvent("Yes, I will pay tomorrow")));

        await _messages.Received(1).ApplyReplyAsync(
            TestData.TenantId,
            "evt-1",
            "9876543210",
            "Yes, I will pay tomorrow",
            Arg.Any<DateTimeOffset?>(),
            Arg.Is<bool>(stop => !stop),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_reply_that_says_stop_inside_a_sentence_is_not_a_stop()
    {
        await Receive(Body(ReplyEvent("please do not stop the classes")));

        await _messages.Received(1).ApplyReplyAsync(
            TestData.TenantId, Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTimeOffset?>(), Arg.Is<bool>(stop => !stop), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_reply_without_an_event_id_is_still_kept()
    {
        var body = Body("""{"type":"reply","from":"9876543210","text":"Hello"}""");

        await Receive(body);

        await _messages.Received(1).ApplyReplyAsync(
            TestData.TenantId, Arg.Is<string?>(id => id == null), "9876543210", "Hello", Arg.Any<DateTimeOffset?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_reply_without_a_sender_is_ignored()
    {
        var result = await Receive(Body("""{"type":"reply","id":"evt-1","text":"STOP"}"""));

        Assert.True(result.IsSuccess);
        await _messages.DidNotReceiveWithAnyArgs().ApplyReplyAsync(default, default, default!, default!, default, default, default);
    }

    [Fact]
    public async Task A_repeated_reply_is_accepted()
    {
        _messages.ApplyReplyAsync(
                TestData.TenantId, Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTimeOffset?>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(new ReplyApplyRecord { Code = "DUPLICATE" });

        var result = await Receive(Body(ReplyEvent("STOP")));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task An_event_type_we_do_not_know_is_ignored()
    {
        var result = await Receive(Body("""{"type":"reaction","from":"9876543210"}"""));

        Assert.True(result.IsSuccess);
        await _messages.DidNotReceiveWithAnyArgs().ApplyReplyAsync(default, default, default!, default!, default, default, default);
        await _messages.DidNotReceiveWithAnyArgs().ApplyDeliveryReportAsync(default, default!, default!, default, default, default);
    }
}
