using Pariksha.Application.Common;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Abstractions;

/// <summary>What the platform's own row starts with. An Admin can change all of it later, except the slug.</summary>
public sealed record NewPlatform(
    Guid Id,
    string Slug,
    string Name,
    string LegalName,
    string ContactEmail,
    string AddressLine1,
    string City,
    string StateCode,
    string Pincode);

/// <summary>What an Admin may change about the platform.</summary>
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

    /// <summary>The platform: the one row everybody belongs to. Null only before the API has started once on a new database.</summary>
    Task<Tenant?> GetPlatformAsync(CancellationToken cancellationToken);

    /// <summary>Makes the platform row when there is none, and returns it.</summary>
    Task<Tenant> EnsurePlatformAsync(NewPlatform platform, CancellationToken cancellationToken);

    Task<Tenant?> UpdateProfileAsync(Guid tenantId, TenantProfile profile, CancellationToken cancellationToken);
}
