using Pariksha.Application.Common;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Abstractions;

public sealed record TenantListQuery(string? Search, string? Status, int Page, int PageSize);

/// <summary>Everything needed to create an institute together with its first admin.</summary>
public sealed record NewTenant(
    Guid Id,
    string Slug,
    string Name,
    string LegalName,
    string Status,
    string Plan,
    string ContactEmail,
    string? ContactPhone,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string StateCode,
    string Pincode,
    bool GstRegistered,
    string? Gstin,
    DateTimeOffset? TrialEndsAt,
    Guid AdminUserId,
    string AdminEmail,
    string AdminEmailKey,
    string AdminName);

/// <summary>What an institute may change about itself.</summary>
public sealed record TenantProfile(
    string Name,
    string LegalName,
    string? LogoUrl,
    string? PrimaryColor,
    string ContactEmail,
    string? ContactPhone,
    string AddressLine1,
    string? AddressLine2,
    string City,
    string StateCode,
    string Pincode,
    bool GstRegistered,
    string? Gstin,
    string Timezone,
    string DefaultLanguage);

public interface ITenantRepository
{
    Task<Tenant?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Tenant?> GetBySlugAsync(string slug, CancellationToken cancellationToken);

    Task<PagedResult<Tenant>> ListAsync(TenantListQuery query, CancellationToken cancellationToken);

    /// <summary>Fails with a validation error when the slug or the admin email is already used.</summary>
    Task<Result<Tenant>> CreateAsync(NewTenant tenant, CancellationToken cancellationToken);

    Task<Tenant?> UpdateProfileAsync(Guid tenantId, TenantProfile profile, CancellationToken cancellationToken);

    Task<Tenant?> UpdatePlatformAsync(Guid id, string plan, string status, DateTimeOffset? trialEndsAt, CancellationToken cancellationToken);
}
