namespace Pariksha.Infrastructure.Seeding;

/// <summary>Bound from the "Seed" section. All of it is optional.</summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    /// <summary>
    /// The Gmail address of the platform owner. When set, a SuperAdmin with this email is created if none
    /// exists, so someone can sign in and create institutes. It is data you choose, so it comes from
    /// configuration (Seed__SuperAdminEmail), not from code.
    /// </summary>
    public string? SuperAdminEmail { get; set; }

    public string SuperAdminName { get; set; } = "Platform Admin";

    /// <summary>
    /// When true (never in Production), creates the "demo-institute" institute with staff and students,
    /// once. Handy for trying the React app.
    /// </summary>
    public bool DemoData { get; set; }

    /// <summary>
    /// Your own Gmail address. It becomes the demo institute's admin, so you can sign in with Google.
    /// The other demo people use example.com addresses, which only work with the development login.
    /// </summary>
    public string? DemoAdminEmail { get; set; }

    public string DemoAdminName { get; set; } = "Demo Admin";
}
