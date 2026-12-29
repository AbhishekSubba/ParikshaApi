using Pariksha.Domain.Messaging;

namespace Pariksha.Application.Abstractions;

/// <summary>
/// How the worker behaves. A class and not a record, so the webhook secret is never written to a log by a stray ToString. The
/// Infrastructure layer fills it from the "WhatsApp" configuration section; these are the values used when nothing is set.
/// </summary>
public sealed class MessagingSettings
{
    public static MessagingSettings Default { get; } = new();

    /// <summary>Messages taken from the queue at once.</summary>
    public int BatchSize { get; init; } = 50;

    /// <summary>The most one run of the worker sends, so one big campaign cannot hold the worker for ever. The next run carries on.</summary>
    public int MaxMessagesPerRun { get; init; } = 500;

    /// <summary>How many messages are sent at the same moment.</summary>
    public int Concurrency { get; init; } = 4;

    /// <summary>A message is tried this many times in all, then marked failed.</summary>
    public int MaxAttempts { get; init; } = RetryPolicy.DefaultMaxAttempts;

    /// <summary>A message "being sent" for longer than this belongs to a worker that stopped; it goes back in the queue.</summary>
    public int StaleMinutes { get; init; } = 10;

    /// <summary>
    /// The shared secret with which the provider (or the relay in front of it) signs delivery reports. It belongs to the platform, not to an
    /// institute. When empty, reports are refused.
    /// </summary>
    public string WebhookSecret { get; init; } = string.Empty;
}
