using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Caching;

public static class ResultsCacheSetup
{
    /// <summary>Redis when <c>Redis:Enabled</c> is true, otherwise a cache inside the API process.</summary>
    public static IServiceCollection AddResultsCache(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RedisOptions>()
            .Bind(configuration.GetSection(RedisOptions.SectionName))
            .Validate(
                options => !options.Enabled || !string.IsNullOrWhiteSpace(options.ConnectionString),
                "Redis:ConnectionString is not set. Set it with the environment variable Redis__ConnectionString or with dotnet user-secrets, or set Redis:Enabled to false.")
            .ValidateOnStart();

        var enabled = configuration.GetSection(RedisOptions.SectionName).GetValue<bool>(nameof(RedisOptions.Enabled));
        if (enabled)
        {
            services.AddSingleton<IResultsCache, RedisResultsCache>();
        }
        else
        {
            services.AddMemoryCache();
            services.AddSingleton<IResultsCache, MemoryResultsCache>();
        }

        return services;
    }
}
