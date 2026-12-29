using Pariksha.Application.Abstractions;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Tests;

/// <summary>A clock the test can read. Time never moves unless the test moves it.</summary>
internal sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 5, 9, 30, 0, TimeSpan.Zero);
}

internal static class TestData
{
    public static readonly Guid TenantId = Guid.Parse("00000000-0000-7000-8000-0000000000a1");
    public static readonly Guid TeacherId = Guid.Parse("00000000-0000-7000-8000-0000000000c1");
    public static readonly Guid AdminId = Guid.Parse("00000000-0000-7000-8000-0000000000b1");

    public static UserAccount Teacher(Action<TeacherOptions>? change = null)
    {
        var options = new TeacherOptions();
        change?.Invoke(options);

        return new UserAccount
        {
            Id = TeacherId,
            TenantId = options.NoTenant ? null : TenantId,
            Email = "rajesh.phy@gmail.com",
            FullName = "Rajesh Kulkarni",
            Role = options.Role,
            Status = options.Status,
            GoogleSubject = options.GoogleSubject,
            Area = "Physics",
            TenantSlug = options.NoTenant ? null : "kota-classes",
            TenantName = options.NoTenant ? null : "Kota Classes",
            TenantStatus = options.NoTenant ? null : options.TenantStatus,
        };
    }

    public static GoogleIdentity Google(string email = "rajesh.phy@gmail.com", string subject = "sub-rajesh", bool verified = true) =>
        new(subject, email, verified, "Rajesh Kulkarni", "https://pic.example/rajesh.png");

    public static StaffMember Staff(Guid? id = null, string role = Roles.Teacher, string area = "Physics") => new()
    {
        Id = id ?? Guid.NewGuid(),
        FullName = "Rajesh Kulkarni",
        Email = "rajesh.phy@gmail.com",
        Role = role,
        Status = UserStatuses.Active,
        Area = area,
    };

    public static Tenant ExistingTenant(string status = TenantStatuses.Trial) => new()
    {
        Id = TenantId,
        Slug = "kota-classes",
        Name = "Kota Classes",
        LegalName = "Kota Classes Pvt Ltd",
        Status = status,
        Plan = "starter",
        ContactEmail = "info@kota.in",
        AddressLine1 = "1 Main Rd",
        City = "Kota",
        StateCode = "08",
        Pincode = "324005",
    };
}

internal sealed class TeacherOptions
{
    public string Role { get; set; } = Roles.Teacher;
    public string Status { get; set; } = UserStatuses.Active;
    public string? GoogleSubject { get; set; } = "sub-rajesh";
    public string TenantStatus { get; set; } = TenantStatuses.Active;
    public bool NoTenant { get; set; }
}
