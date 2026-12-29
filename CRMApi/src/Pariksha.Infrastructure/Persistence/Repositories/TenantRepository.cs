using Npgsql;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class TenantRepository : ITenantRepository
{
    private readonly IDbExecutor _db;

    public TenantRepository(IDbExecutor db)
    {
        _db = db;
    }

    // The tenants table has no row-level security: it is the tenant. Routines filter on the id.

    public Task<Tenant?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<Tenant>(
            DbScope.Platform,
            "fn_tenants_get",
            new { id },
            cancellationToken);

    public Task<Tenant?> GetBySlugAsync(string slug, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<Tenant>(
            DbScope.Platform,
            "fn_tenants_get_by_slug",
            new { slug },
            cancellationToken);

    public async Task<PagedResult<Tenant>> ListAsync(TenantListQuery query, CancellationToken cancellationToken)
    {
        var offset = (query.Page - 1) * query.PageSize;

        var items = await _db.QueryAsync<Tenant>(
            DbScope.Platform,
            "fn_tenants_list",
            new { search = query.Search, status = query.Status, limit = query.PageSize, offset },
            cancellationToken);

        var total = await _db.ScalarAsync<long>(
            DbScope.Platform,
            "fn_tenants_count",
            new { search = query.Search, status = query.Status },
            cancellationToken);

        return new PagedResult<Tenant>(items, total, query.Page, query.PageSize);
    }

    public async Task<Result<Tenant>> CreateAsync(NewTenant tenant, CancellationToken cancellationToken)
    {
        try
        {
            var created = await _db.QueryFirstOrDefaultAsync<Tenant>(
                DbScope.Platform,
                "fn_tenants_create",
                new
                {
                    id = tenant.Id,
                    slug = tenant.Slug,
                    name = tenant.Name,
                    legalName = tenant.LegalName,
                    status = tenant.Status,
                    plan = tenant.Plan,
                    contactEmail = tenant.ContactEmail,
                    contactPhone = tenant.ContactPhone,
                    addressLine1 = tenant.AddressLine1,
                    addressLine2 = tenant.AddressLine2,
                    city = tenant.City,
                    stateCode = tenant.StateCode,
                    pincode = tenant.Pincode,
                    gstRegistered = tenant.GstRegistered,
                    gstin = tenant.Gstin,
                    trialEndsAt = tenant.TrialEndsAt,
                    adminUserId = tenant.AdminUserId,
                    adminEmail = tenant.AdminEmail,
                    adminEmailKey = tenant.AdminEmailKey,
                    adminName = tenant.AdminName,
                },
                cancellationToken);

            return created ?? throw new InvalidOperationException("fn_tenants_create returned no row.");
        }
        catch (PostgresException exception) when (PostgresErrors.IsUnique(exception, "ux_tenants_slug"))
        {
            return Errors.SlugTaken;
        }
        catch (PostgresException exception) when (PostgresErrors.IsUnique(exception, "ux_users_email_key"))
        {
            return Errors.ValidationField("adminEmail", "This email already belongs to another account.");
        }
    }

    public Task<Tenant?> UpdateProfileAsync(Guid tenantId, TenantProfile profile, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<Tenant>(
            DbScope.ForTenant(tenantId),
            "fn_tenants_update_profile",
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

    public Task<Tenant?> UpdatePlatformAsync(Guid id, string plan, string status, DateTimeOffset? trialEndsAt, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<Tenant>(
            DbScope.Platform,
            "fn_tenants_update_platform",
            new { id, plan, status, trialEndsAt },
            cancellationToken);
}
