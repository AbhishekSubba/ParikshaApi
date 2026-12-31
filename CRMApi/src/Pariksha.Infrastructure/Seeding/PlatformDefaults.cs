using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Seeding;

/// <summary>
/// What the platform's own row starts with. The address is a placeholder: set the real legal name, address and GST number with
/// PUT /api/v1/platform/profile before the first real receipt.
/// </summary>
internal static class PlatformDefaults
{
    public static NewPlatform New() => new(
        Id: Guid.CreateVersion7(),
        Slug: "pariksha",
        Name: "Pariksha4U",
        LegalName: "Pariksha",
        ContactEmail: "contact@example.com",
        AddressLine1: "Address not set",
        City: "Not set",
        StateCode: "27",
        Pincode: "000000");
}
