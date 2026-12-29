using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pariksha.Application.Abstractions;
using StackExchange.Redis;

namespace Pariksha.Infrastructure.Caching;

/// <summary>
/// The leaderboard cache in Redis. Every call is allowed to fail: a cache that is down must slow a screen down, never
/// break it, so errors are logged and the caller reads the database instead.
/// </summary>
public sealed class RedisResultsCache : IResultsCache, IAsyncDisposable
{
    private readonly RedisOptions _options;
    private readonly ILogger<RedisResultsCache> _logger;
    private readonly SemaphoreSlim _connecting = new(1, 1);
    private IConnectionMultiplexer? _connection;

    public RedisResultsCache(IOptions<RedisOptions> options, ILogger<RedisResultsCache> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string?> GetAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            var database = await GetDatabaseAsync(cancellationToken);
            var value = await database.StringGetAsync(ResultsCacheKeys.Entry(_options.KeyPrefix, key));
            return value.HasValue ? value.ToString() : null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "The results cache could not be read. The database is used instead.");
            return null;
        }
    }

    public async Task SetAsync(string key, string value, TimeSpan timeToLive, CancellationToken cancellationToken)
    {
        try
        {
            var database = await GetDatabaseAsync(cancellationToken);
            await database.StringSetAsync(ResultsCacheKeys.Entry(_options.KeyPrefix, key), value, timeToLive);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "The results cache could not be written.");
        }
    }

    public async Task<long> GetVersionAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken)
    {
        try
        {
            var database = await GetDatabaseAsync(cancellationToken);
            var value = await database.StringGetAsync(ResultsCacheKeys.Version(_options.KeyPrefix, tenantId, testId));
            return value.HasValue && long.TryParse(value.ToString(), out var version) ? version : 0L;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "The results cache version could not be read.");
            return 0L;
        }
    }

    public async Task BumpVersionAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken)
    {
        try
        {
            var database = await GetDatabaseAsync(cancellationToken);
            await database.StringIncrementAsync(ResultsCacheKeys.Version(_options.KeyPrefix, tenantId, testId));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Copies stay for their time-to-live (about 20 seconds) and then expire by themselves.
            _logger.LogWarning(exception, "The results cache version could not be raised.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.CloseAsync();
            _connection.Dispose();
        }

        _connecting.Dispose();
    }

    /// <summary>Connects on first use, so a Redis that is down at start-up does not stop the API from starting.</summary>
    private async Task<IDatabase> GetDatabaseAsync(CancellationToken cancellationToken)
    {
        var connection = _connection;
        if (connection is { IsConnected: true })
        {
            return connection.GetDatabase();
        }

        await _connecting.WaitAsync(cancellationToken);
        try
        {
            if (_connection is null)
            {
                var configuration = ConfigurationOptions.Parse(_options.ConnectionString);

                // Do not throw when Redis is not there yet. The multiplexer keeps trying in the background.
                configuration.AbortOnConnectFail = false;
                configuration.ConnectTimeout = 2000;
                configuration.SyncTimeout = 1000;
                configuration.AsyncTimeout = 1000;
                _connection = await ConnectionMultiplexer.ConnectAsync(configuration);
            }

            return _connection.GetDatabase();
        }
        finally
        {
            _connecting.Release();
        }
    }
}
