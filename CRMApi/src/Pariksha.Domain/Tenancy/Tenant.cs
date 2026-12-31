namespace Pariksha.Domain.Tenancy;

/// <summary>The platform's own details. Properties are settable so Dapper can fill them from the platform_profile table.</summary>
public sealed class Tenant
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string LegalName { get; init; } = string.Empty;
    public string Status { get; init; } = TenantStatuses.Active;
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
    public string SacCode { get; init; } = "999293";
    public decimal GstRate { get; init; } = 18m;
    public string Timezone { get; init; } = "Asia/Kolkata";
    public string DefaultLanguage { get; init; } = "en";
    public DateTimeOffset? TrialEndsAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}
