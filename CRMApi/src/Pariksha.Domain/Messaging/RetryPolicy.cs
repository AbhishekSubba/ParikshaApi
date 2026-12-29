namespace Pariksha.Domain.Messaging;

/// <summary>How long the worker waits before it tries a message again, and when it gives up.</summary>
public static class RetryPolicy
{
    /// <summary>A message is tried this many times in all, then marked failed.</summary>
    public const int DefaultMaxAttempts = 5;

    /// <summary>
    /// The wait after a failed try. <paramref name="attempts"/> counts the try that just failed: one minute after the first, five after the
    /// second, fifteen after the third, an hour after that.
    /// </summary>
    public static TimeSpan Delay(int attempts) => attempts switch
    {
        <= 1 => TimeSpan.FromMinutes(1),
        2 => TimeSpan.FromMinutes(5),
        3 => TimeSpan.FromMinutes(15),
        _ => TimeSpan.FromHours(1),
    };

    public static DateTimeOffset NextAttemptAt(int attempts, DateTimeOffset now) => now + Delay(attempts);

    public static bool ShouldRetry(int attempts, int maxAttempts) => attempts < maxAttempts;
}
