namespace Pariksha.Infrastructure.Persistence;

/// <summary>
/// Whether a database call is platform work. The executor turns this into the setting app.platform for the length of one
/// transaction. The database has one platform and no institutes, so the id is not sent: only the audit log's delete rule reads the setting.
/// </summary>
public readonly record struct DbScope(Guid? TenantId, bool IsPlatform)
{
    /// <summary>Ordinary work of the platform. It cannot delete from the audit log.</summary>
    public static DbScope ForTenant(Guid tenantId) => new(tenantId, false);

    /// <summary>
    /// Sign-in and token refresh, SuperAdmin work, seeding and background jobs. It may delete old rows of the audit log.
    /// </summary>
    public static DbScope Platform => new(null, true);
}
