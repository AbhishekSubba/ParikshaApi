namespace Pariksha.Domain.Platform;

/// <summary>What the SuperAdmin can delete and bring back. Payments, receipts, attempts and the audit log are records and are not here.</summary>
public static class PlatformKinds
{
    public static readonly IReadOnlyList<string> All = ["people", "tests", "series", "questions", "batches", "leads", "coupons"];

    public static bool IsValid(string? kind) => kind is not null && All.Contains(kind, StringComparer.Ordinal);
}

/// <summary>The numbers on the SuperAdmin's home screen. From fn_platform_overview.</summary>
public sealed class PlatformOverviewRecord
{
    public int Admins { get; init; }
    public int Teachers { get; init; }
    public int Counsellors { get; init; }
    public int Accounts { get; init; }
    public int Students { get; init; }
    public int StudentsThisWeek { get; init; }
    public int GuestsThisWeek { get; init; }
    public int TestSeries { get; init; }
    public int PreviousYearSeries { get; init; }
    public int TestsDraft { get; init; }
    public int TestsToCheck { get; init; }
    public int TestsApproved { get; init; }
    public int TestsScheduled { get; init; }
    public int TestsLive { get; init; }
    public int Questions { get; init; }
    public int AttemptsThisWeek { get; init; }
    public int OpenLeads { get; init; }

    /// <summary>People who applied to teach and wait for an answer.</summary>
    public int TeacherApplications { get; init; }
}

/// <summary>One row of anything the SuperAdmin manages. From fn_platform_items.</summary>
public sealed class PlatformItemRecord
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;

    /// <summary>A role, a status or a stage.</summary>
    public string Tag { get; init; } = string.Empty;

    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? DeletedAt { get; init; }
    public long TotalCount { get; init; }
}
