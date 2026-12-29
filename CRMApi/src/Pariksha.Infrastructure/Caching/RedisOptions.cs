namespace Pariksha.Infrastructure.Caching;

/// <summary>Bound from the "Redis" section. Redis is optional: without it the leaderboard cache lives inside each API process.</summary>
public sealed class RedisOptions
{
    public const string SectionName = "Redis";

    /// <summary>
    /// True to keep the leaderboard cache in Redis and to let several API processes share live leaderboard updates
    /// (the SignalR backplane). False for one API process on a developer's PC.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>For example "localhost:6379". Set it with the environment variable Redis__ConnectionString or with dotnet user-secrets, never in a file.</summary>
    public string ConnectionString { get; set; } = string.Empty;

    /// <summary>Put in front of every key and channel, so one Redis can serve more than one environment.</summary>
    public string KeyPrefix { get; set; } = "pariksha";
}
