namespace Pariksha.Infrastructure.Jobs;

/// <summary>Bound from the "Hangfire" section.</summary>
public sealed class HangfireOptions
{
    public const string SectionName = "Hangfire";

    /// <summary>
    /// When false the API does not start Hangfire at all: no job storage, no worker, no recurring jobs. Use it
    /// for a copy of the API that should only answer requests, or for tests.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>How many jobs one API process runs at the same time.</summary>
    public int WorkerCount { get; set; } = 4;
}
