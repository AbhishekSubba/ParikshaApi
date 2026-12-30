using Microsoft.Extensions.Caching.Memory;
using Pariksha.Api.Http;
using Pariksha.Application.Abstractions;
using Pariksha.Infrastructure.Auth;

namespace Pariksha.Api.Middleware;

/// <summary>
/// Tells the public endpoints (the catalogue, prices, visitors) which row is the platform. There is one, so the request has nothing to
/// choose: a signed-in request takes it from the access token, any other request from the database. Nothing the caller sends counts.
/// </summary>
public sealed class PlatformContextMiddleware
{
    private const string CacheKey = "platform";

    private static readonly TimeSpan CacheTime = TimeSpan.FromMinutes(1);

    private readonly RequestDelegate _next;

    public PlatformContextMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, TenantContext tenantContext, ITenantRepository tenants, IMemoryCache cache)
    {
        if (Guid.TryParse(context.User.FindFirst(JwtTokenService.TenantIdClaim)?.Value, out var claimTenantId))
        {
            tenantContext.Set(claimTenantId, context.User.FindFirst(JwtTokenService.TenantSlugClaim)?.Value);
        }
        else if (NeedsPlatform(context))
        {
            if (!cache.TryGetValue(CacheKey, out (Guid Id, string Slug) known))
            {
                var platform = await tenants.GetPlatformAsync(context.RequestAborted);
                if (platform is not null)
                {
                    known = (platform.Id, platform.Slug);
                    cache.Set(CacheKey, known, CacheTime);
                }
            }

            if (known.Id != Guid.Empty)
            {
                tenantContext.Set(known.Id, known.Slug);
            }
        }

        await _next(context);
    }

    /// <summary>The health check must answer when the database does not, so it never waits for it here.</summary>
    private static bool NeedsPlatform(HttpContext context) =>
        context.Request.Path.StartsWithSegments("/api") && !context.Request.Path.StartsWithSegments("/api/v1/health");
}
