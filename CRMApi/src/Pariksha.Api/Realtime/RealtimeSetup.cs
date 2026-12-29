using Pariksha.Application.Abstractions;
using Pariksha.Infrastructure.Caching;
using StackExchange.Redis;

namespace Pariksha.Api.Realtime;

public static class RealtimeSetup
{
    /// <summary>
    /// SignalR for the live leaderboard. With <c>Redis:Enabled</c> the messages travel through Redis, so a score saved by
    /// one API process reaches the browsers connected to another one.
    /// </summary>
    public static IServiceCollection AddResultsRealtime(this IServiceCollection services, IConfiguration configuration)
    {
        var signalR = services.AddSignalR();

        var redis = configuration.GetSection(RedisOptions.SectionName).Get<RedisOptions>() ?? new RedisOptions();
        if (redis.Enabled && !string.IsNullOrWhiteSpace(redis.ConnectionString))
        {
            signalR.AddStackExchangeRedis(redis.ConnectionString, options =>
            {
                options.Configuration.ChannelPrefix = RedisChannel.Literal(redis.KeyPrefix);
                options.Configuration.AbortOnConnectFail = false;
            });
        }

        // After the Application layer's do-nothing notifier: the last registration wins.
        services.AddSingleton<IResultsNotifier, SignalRResultsNotifier>();
        return services;
    }
}
