using Pariksha.Application.Abstractions;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class TenantRepository : ITenantRepository
{
    private readonly IDbExecutor _db;

    public TenantRepository(IDbExecutor db)
    {
        _db = db;
    }

    // There is one row (platform_profile). An id or a slug that is not its own finds nothing, as before.

    public async Task<Tenant?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await GetPlatformAsync(cancellationToken) is { } platform && platform.Id == id ? platform : null;

    public async Task<Tenant?> GetBySlugAsync(string slug, CancellationToken cancellationToken) =>
        await GetPlatformAsync(cancellationToken) is { } platform && string.Equals(platform.Slug, slug, StringComparison.OrdinalIgnoreCase) ? platform : null;

    public Task<Tenant?> GetPlatformAsync(CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<Tenant>(DbScope.Platform, "fn_platform_get", null, cancellationToken);

    public async Task<Tenant> EnsurePlatformAsync(NewPlatform platform, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<Tenant>(
            DbScope.Platform,
            "fn_platform_ensure",
            new
            {
                id = platform.Id,
                slug = platform.Slug,
                name = platform.Name,
                legalName = platform.LegalName,
                contactEmail = platform.ContactEmail,
                addressLine1 = platform.AddressLine1,
                city = platform.City,
                stateCode = platform.StateCode,
                pincode = platform.Pincode,
            },
            cancellationToken)
        ?? throw new InvalidOperationException("fn_platform_ensure returned no row.");

    public Task<Tenant?> UpdateProfileAsync(Guid tenantId, TenantProfile profile, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<Tenant>(
            DbScope.ForTenant(tenantId),
            "fn_platform_update_profile",
            new
            {
                tenantId,
                name = profile.Name,
                legalName = profile.LegalName,
                logoUrl = profile.LogoUrl,
                primaryColor = profile.PrimaryColor,
                contactEmail = profile.ContactEmail,
                contactPhone = profile.ContactPhone,
                addressLine1 = profile.AddressLine1,
                addressLine2 = profile.AddressLine2,
                city = profile.City,
                stateCode = profile.StateCode,
                pincode = profile.Pincode,
                gstRegistered = profile.GstRegistered,
                gstin = profile.Gstin,
                timezone = profile.Timezone,
                defaultLanguage = profile.DefaultLanguage,
            },
            cancellationToken);
}
