namespace Pariksha.Application.Dtos;

/// <summary>What the login page needs. Safe to show to anyone.</summary>
public sealed record PublicInstituteDto
{
    public string Slug { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? LogoUrl { get; init; }
    public string? PrimaryColor { get; init; }
    public string DefaultLanguage { get; init; } = "en";
}

public sealed record InstituteDto
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string LegalName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string Plan { get; init; } = string.Empty;
    public string? LogoUrl { get; init; }
    public string? PrimaryColor { get; init; }
    public string ContactEmail { get; init; } = string.Empty;
    public string? ContactPhone { get; init; }
    public string AddressLine1 { get; init; } = string.Empty;
    public string? AddressLine2 { get; init; }
    public string City { get; init; } = string.Empty;
    public string StateCode { get; init; } = string.Empty;
    public string Pincode { get; init; } = string.Empty;
    public bool GstRegistered { get; init; }
    public string? Gstin { get; init; }
    public string SacCode { get; init; } = string.Empty;
    public decimal GstRate { get; init; }
    public string Timezone { get; init; } = string.Empty;
    public string DefaultLanguage { get; init; } = string.Empty;
    public DateTimeOffset? TrialEndsAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>PUT /institute. Slug, plan and status cannot be changed here.</summary>
public sealed record UpdateInstituteRequest(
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

/// <summary>POST /platform/tenants. Creates the institute and invites its first admin.</summary>
public sealed record CreateTenantRequest(
    string Slug,
    string Name,
    string LegalName,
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
    int TrialDays,
    string AdminName,
    string AdminEmail);

/// <summary>PUT /platform/tenants/{id}</summary>
public sealed record UpdateTenantRequest(string Plan, string Status, DateTimeOffset? TrialEndsAt);
