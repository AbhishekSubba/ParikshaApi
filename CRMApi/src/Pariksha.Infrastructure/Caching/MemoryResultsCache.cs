using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Caching;

/// <summary>
/// The leaderboard cache for one API process, used when Redis is off. Two API processes would each keep their own copy
/// and their own version number, so a leaderboard could stay stale in one of them for the length of the time-to-live
/// (about 20 seconds). That is why Redis is on in any setup with more than one instance.
/// </summary>
public sealed class MemoryResultsCache : IResultsCache
{
    private readonly IMemoryCache _cache;
    private readonly ConcurrentDictionary<(Guid TenantId, Guid TestId), long> _versions = new();

    public MemoryResultsCache(IMemoryCache cache)
    {
        _cache = cache;
    }

    public Task<string?> GetAsync(string key, CancellationToken cancellationToken) =>
        Task.FromResult(_cache.TryGetValue(key, out string? value) ? value : null);

    public Task SetAsync(string key, string value, TimeSpan timeToLive, CancellationToken cancellationToken)
    {
        _cache.Set(key, value, timeToLive);
        return Task.CompletedTask;
    }

    public Task<long> GetVersionAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken) =>
        Task.FromResult(_versions.TryGetValue((tenantId, testId), out var version) ? version : 0L);

    public Task BumpVersionAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken)
    {
        _versions.AddOrUpdate((tenantId, testId), 1L, (_, current) => current + 1);
        return Task.CompletedTask;
    }
}
