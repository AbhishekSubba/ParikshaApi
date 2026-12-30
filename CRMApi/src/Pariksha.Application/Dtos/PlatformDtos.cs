namespace Pariksha.Application.Dtos;

/// <summary>The numbers on the SuperAdmin's home screen.</summary>
public sealed record PlatformOverviewDto
{
    public int Admins { get; init; }
    public int Teachers { get; init; }
    public int Counsellors { get; init; }
    public int Accounts { get; init; }
    public int Students { get; init; }
    public int StudentsThisWeek { get; init; }

    /// <summary>Browsers that took papers without signing in.</summary>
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

/// <summary>One row on the SuperAdmin's "manage everything" screen.</summary>
public sealed record PlatformItemDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;

    /// <summary>A role (superadmin, admin, teacher ...) for people, a status or stage for the rest.</summary>
    public string Tag { get; init; } = string.Empty;

    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? DeletedAt { get; init; }

    /// <summary>False for a super admin, who cannot be deleted.</summary>
    public bool CanDelete { get; init; }
}

/// <summary>GET /platform/items/{kind}</summary>
public sealed class PlatformItemsQuery
{
    public string? Search { get; set; }

    /// <summary>true lists what was deleted, so it can be brought back.</summary>
    public bool Deleted { get; set; }

    public int? Page { get; set; }
    public int? PageSize { get; set; }
}
