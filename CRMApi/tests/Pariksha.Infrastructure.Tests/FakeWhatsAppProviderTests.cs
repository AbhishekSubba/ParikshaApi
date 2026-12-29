using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Pariksha.Application.Abstractions;
using Pariksha.Infrastructure.WhatsApp;

namespace Pariksha.Infrastructure.Tests;

public sealed class FakeWhatsAppProviderTests
{
    private sealed class TestClock : IClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 5, 9, 30, 0, TimeSpan.Zero);
    }

    private readonly TestClock _clock = new();

    private FakeWhatsAppProvider Provider(Action<FakeWhatsAppOptions>? change = null)
    {
        var options = new WhatsAppOptions();
        change?.Invoke(options.Fake);
        return new FakeWhatsAppProvider(_clock, Options.Create(options), NullLogger<FakeWhatsAppProvider>.Instance);
    }

    private static OutgoingWhatsAppMessage Message(string phone = "9876543210") => new(
        Guid.Parse("00000000-0000-7000-8000-000000000f03"),
        Guid.Parse("00000000-0000-7000-8000-0000000000a1"),
        phone,
        "Hello Rahul Verma, your fee is due.",
        "Fee reminder",
        null,
        new Dictionary<string, string> { ["Student name"] = "Rahul Verma" });

    private const string Body = "Hello [Student name], your fee of [Amount] is due on [Due date]. Please pay at the front desk.";

    // ---- Sending ----

    [Fact]
    public async Task A_message_is_taken_and_reported_delivered_by_default()
    {
        var result = await Provider().SendAsync(Message(), CancellationToken.None);

        Assert.Equal(WhatsAppSendStatus.Delivered, result.Status);
        Assert.StartsWith("fake.", result.ProviderMessageId);
        Assert.True(result.IsAccepted);
    }

    [Fact]
    public async Task With_auto_delivery_off_a_message_is_only_sent()
    {
        var result = await Provider(fake => fake.AutoDeliver = false).SendAsync(Message(), CancellationToken.None);

        Assert.Equal(WhatsAppSendStatus.Sent, result.Status);
        Assert.True(result.IsAccepted);
    }

    [Fact]
    public async Task Every_message_gets_an_id_of_its_own()
    {
        var provider = Provider();

        var first = await provider.SendAsync(Message(), CancellationToken.None);
        var second = await provider.SendAsync(Message(), CancellationToken.None);

        Assert.NotEqual(first.ProviderMessageId, second.ProviderMessageId);
    }

    [Fact]
    public async Task A_number_ending_in_four_zeros_is_refused_for_good()
    {
        var result = await Provider().SendAsync(Message("9876540000"), CancellationToken.None);

        Assert.Equal(WhatsAppSendStatus.PermanentFailure, result.Status);
        Assert.Null(result.ProviderMessageId);
        Assert.False(result.IsAccepted);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public async Task A_number_ending_in_four_nines_fails_for_now()
    {
        var result = await Provider().SendAsync(Message("9876549999"), CancellationToken.None);

        Assert.Equal(WhatsAppSendStatus.TemporaryFailure, result.Status);
        Assert.Null(result.ProviderMessageId);
        Assert.False(result.IsAccepted);
    }

    // ---- Templates ----

    [Fact]
    public async Task A_template_is_taken_and_gets_an_id()
    {
        var result = await Provider().SubmitTemplateAsync("Fee reminder", Body, ["Student name", "Amount", "Due date"], CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.StartsWith("fake-", result.Value);
    }

    [Fact]
    public async Task A_template_waits_for_a_while_and_is_then_approved()
    {
        var provider = Provider(fake => fake.ApprovalSeconds = 45);
        var id = (await provider.SubmitTemplateAsync("Fee reminder", Body, [], CancellationToken.None)).Value;

        var before = await provider.GetTemplateReviewAsync(id, CancellationToken.None);
        _clock.UtcNow = _clock.UtcNow.AddSeconds(44);
        var almost = await provider.GetTemplateReviewAsync(id, CancellationToken.None);
        _clock.UtcNow = _clock.UtcNow.AddSeconds(1);
        var after = await provider.GetTemplateReviewAsync(id, CancellationToken.None);

        Assert.Equal(WhatsAppReviewStatus.Pending, before.Value.Status);
        Assert.Equal(WhatsAppReviewStatus.Pending, almost.Value.Status);
        Assert.Equal(WhatsAppReviewStatus.Approved, after.Value.Status);
        Assert.Null(after.Value.Reason);
    }

    [Fact]
    public async Task With_no_wait_a_template_is_approved_at_once()
    {
        var provider = Provider(fake => fake.ApprovalSeconds = 0);
        var id = (await provider.SubmitTemplateAsync("Fee reminder", Body, [], CancellationToken.None)).Value;

        var review = await provider.GetTemplateReviewAsync(id, CancellationToken.None);

        Assert.Equal(WhatsAppReviewStatus.Approved, review.Value.Status);
    }

    [Fact]
    public async Task A_template_that_promises_results_is_rejected_with_a_reason()
    {
        var provider = Provider(fake => fake.ApprovalSeconds = 0);
        var id = (await provider.SubmitTemplateAsync("Result promise", "Join us, selection in IIT is Guaranteed for every student.", [], CancellationToken.None)).Value;

        var review = await provider.GetTemplateReviewAsync(id, CancellationToken.None);

        Assert.Equal(WhatsAppReviewStatus.Rejected, review.Value.Status);
        Assert.False(string.IsNullOrWhiteSpace(review.Value.Reason));
    }

    [Fact]
    public async Task A_rejection_is_still_pending_until_the_wait_is_over()
    {
        var provider = Provider(fake => fake.ApprovalSeconds = 30);
        var id = (await provider.SubmitTemplateAsync("Result promise", "Join us, selection is guaranteed for every student.", [], CancellationToken.None)).Value;

        var review = await provider.GetTemplateReviewAsync(id, CancellationToken.None);

        Assert.Equal(WhatsAppReviewStatus.Pending, review.Value.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("wamid.123")]
    [InlineData("fake-abc-a-1234")]
    [InlineData("fake-1796463000-x-1234")]
    [InlineData("fake-1796463000")]
    public async Task An_id_the_provider_never_gave_out_is_an_error(string id)
    {
        var review = await Provider().GetTemplateReviewAsync(id, CancellationToken.None);

        Assert.True(review.IsFailure);
        Assert.Equal("WHATSAPP_PROVIDER_ERROR", review.Error.Code);
    }

    // ---- Settings ----

    [Fact]
    public void The_defaults_are_the_documented_ones()
    {
        var options = new WhatsAppOptions();

        Assert.Equal("fake", options.Provider);
        Assert.Equal(50, options.BatchSize);
        Assert.Equal(500, options.MaxMessagesPerRun);
        Assert.Equal(4, options.Concurrency);
        Assert.Equal(5, options.MaxAttempts);
        Assert.Equal(10, options.StaleMinutes);
        Assert.Equal(string.Empty, options.WebhookSecret);
        Assert.Equal(45, options.Fake.ApprovalSeconds);
        Assert.True(options.Fake.AutoDeliver);
    }

    [Fact]
    public void The_worker_gets_the_settings_as_they_are_configured()
    {
        var settings = new WhatsAppOptions
        {
            BatchSize = 20,
            MaxMessagesPerRun = 100,
            Concurrency = 2,
            MaxAttempts = 3,
            StaleMinutes = 15,
            WebhookSecret = "a-secret",
        }.ToSettings();

        Assert.Equal(20, settings.BatchSize);
        Assert.Equal(100, settings.MaxMessagesPerRun);
        Assert.Equal(2, settings.Concurrency);
        Assert.Equal(3, settings.MaxAttempts);
        Assert.Equal(15, settings.StaleMinutes);
        Assert.Equal("a-secret", settings.WebhookSecret);
    }
}
