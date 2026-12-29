namespace Pariksha.Infrastructure.Auditing;

/// <summary>Bound from the "Audit" section.</summary>
public sealed class AuditOptions
{
    public const string SectionName = "Audit";

    /// <summary>The fewest days a row may be kept when a limit is set, so a typing mistake cannot erase last week's log.</summary>
    public const int MinimumRetentionDays = 30;

    /// <summary>
    /// How many days a row of the audit log is kept. A daily background job deletes older rows. Zero keeps every row. The job runs only when
    /// Hangfire is on. The default is two years.
    /// </summary>
    public int RetentionDays { get; set; } = 730;

    public bool IsValid => RetentionDays == 0 || RetentionDays >= MinimumRetentionDays;
}
