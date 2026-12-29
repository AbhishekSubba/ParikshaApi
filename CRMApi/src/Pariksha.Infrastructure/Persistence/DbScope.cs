namespace Pariksha.Infrastructure.Persistence;

/// <summary>
/// Whose rows a database call may see. The executor turns this into the settings that row-level
/// security reads (app.tenant_id and app.platform) for the length of one transaction.
/// </summary>
public readonly record struct DbScope(Guid? TenantId, bool IsPlatform)
{
    /// <summary>Work for one institute. Rows of other institutes are invisible.</summary>
    public static DbScope ForTenant(Guid tenantId) => new(tenantId, false);

    /// <summary>
    /// Work across institutes: sign-in and token refresh (the institute is not known yet), SuperAdmin
    /// work, seeding and background jobs.
    /// </summary>
    public static DbScope Platform => new(null, true);
}
