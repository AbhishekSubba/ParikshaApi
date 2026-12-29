using Pariksha.Application.Abstractions;
using Pariksha.Domain.Messaging;

namespace Pariksha.Infrastructure.WhatsApp;

/// <summary>
/// Settings for WhatsApp messaging, bound from the "WhatsApp" section. The provider account belongs to the platform, not to an institute, so
/// everything here is platform-wide. Nothing in this class is a secret except <see cref="WebhookSecret"/>, which comes from the
/// environment variable WhatsApp__WebhookSecret or from dotnet user-secrets.
/// </summary>
public sealed class WhatsAppOptions
{
    public const string SectionName = "WhatsApp";

    /// <summary>The only provider built in. It logs messages instead of sending them. A real provider is added as another implementation of IWhatsAppProvider.</summary>
    public const string FakeProvider = "fake";

    public string Provider { get; set; } = FakeProvider;

    /// <summary>Messages taken from the queue at once.</summary>
    public int BatchSize { get; set; } = 50;

    /// <summary>The most one run of the worker sends. The next run, a minute later, carries on.</summary>
    public int MaxMessagesPerRun { get; set; } = 500;

    /// <summary>How many messages are sent at the same moment.</summary>
    public int Concurrency { get; set; } = 4;

    /// <summary>A message is tried this many times in all, then marked failed.</summary>
    public int MaxAttempts { get; set; } = RetryPolicy.DefaultMaxAttempts;

    /// <summary>Minutes after which a message "being sent" is taken to belong to a worker that stopped.</summary>
    public int StaleMinutes { get; set; } = 10;

    /// <summary>The secret the provider signs delivery reports with. Empty refuses every report.</summary>
    public string WebhookSecret { get; set; } = string.Empty;

    public FakeWhatsAppOptions Fake { get; set; } = new();

    public MessagingSettings ToSettings() => new()
    {
        BatchSize = BatchSize,
        MaxMessagesPerRun = MaxMessagesPerRun,
        Concurrency = Concurrency,
        MaxAttempts = MaxAttempts,
        StaleMinutes = StaleMinutes,
        WebhookSecret = WebhookSecret,
    };
}

/// <summary>How the logging provider behaves, so the screens can be tried without WhatsApp.</summary>
public sealed class FakeWhatsAppOptions
{
    /// <summary>Seconds after which a template sent for approval is approved. Real approval takes hours.</summary>
    public int ApprovalSeconds { get; set; } = 45;

    /// <summary>When true every message is reported delivered at once, so a campaign shows its delivered count. Read and replied counts come only from reports.</summary>
    public bool AutoDeliver { get; set; } = true;
}
