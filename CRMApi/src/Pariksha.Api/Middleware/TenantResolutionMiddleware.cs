using Microsoft.Extensions.Caching.Memory;
using Pariksha.Api.Http;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Infrastructure.Auth;

namespace Pariksha.Api.Middleware;

/// <summary>
/// Works out which institute a request is about. A signed-in request takes it from the access token,
/// which the person cannot change. A public request, such as the login page, sends X-Tenant: slug.
/// If both are present they must agree.
/// </summary>
public sealed class TenantResolutionMiddleware
{
    public const string HeaderName = "X-Tenant";

    private static readonly TimeSpan SlugCacheTime = TimeSpan.FromMinutes(1);

    private readonly RequestDelegate _next;

    public TenantResolutionMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, TenantContext tenantContext, ITenantRepository tenants, IMemoryCache cache)
    {
        var header = context.Request.Headers[HeaderName].FirstOrDefault()?.Trim().ToLowerInvariant();
        var claimSlug = context.User.FindFirst(JwtTokenService.TenantSlugClaim)?.Value;

        if (Guid.TryParse(context.User.FindFirst(JwtTokenService.TenantIdClaim)?.Value, out var claimTenantId))
        {
            if (!string.IsNullOrEmpty(header) && !string.Equals(header, claimSlug, StringComparison.OrdinalIgnoreCase))
            {
                await ApiErrors.WriteAsync(context, Errors.TenantMismatch);
                return;
            }

            tenantContext.Set(claimTenantId, claimSlug);
        }
        else if (!string.IsNullOrEmpty(header))
        {
            var cacheKey = $"tenant-by-slug:{header}";
            if (!cache.TryGetValue(cacheKey, out (Guid Id, string Slug) known))
            {
                var tenant = await tenants.GetBySlugAsync(header, context.RequestAborted);
                if (tenant is null)
                {
                    // Not cached, so a newly created institute works straight away.
                    await ApiErrors.WriteAsync(context, Errors.InstituteNotFound);
                    return;
                }

                known = (tenant.Id, tenant.Slug);
                cache.Set(cacheKey, known, SlugCacheTime);
            }

            tenantContext.Set(known.Id, known.Slug);
        }

        await _next(context);
    }
}
