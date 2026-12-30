namespace Pariksha.Domain.Assessment;

/// <summary>
/// The status of a test. The database keeps five (draft, scheduled, live, closed, archived). The React app
/// shows four, with closed and archived both as "ended".
/// </summary>
public static class TestStatuses
{
    public const string Draft = "draft";
    public const string Scheduled = "scheduled";
    public const string Live = "live";
    public const string Closed = "closed";
    public const string Archived = "archived";

    /// <summary>What the React app calls a test whose window has closed.</summary>
    public const string Ended = "ended";

    /// <summary>List filter: a draft that waits for an Admin to check it.</summary>
    public const string ToCheck = "to-check";

    /// <summary>List filter: a draft that an Admin approved, so it may go live.</summary>
    public const string Approved = "approved";

    /// <summary>What a person can ask the list for: a status, or a step of the checking.</summary>
    public static readonly IReadOnlyList<string> Filterable = [Draft, ToCheck, Approved, Scheduled, Live, Ended];

    public static bool IsFilterable(string? value) => value is not null && Filterable.Contains(value, StringComparer.Ordinal);

    public static string ToClient(string status) => status is Closed or Archived ? Ended : status;

    /// <summary>A live or finished test can no longer be changed.</summary>
    public static bool IsLocked(string status) => status is Live or Closed or Archived or Ended;
}

/// <summary>
/// Where a test stands in the checking. A teacher or an Admin sends a draft, an Admin approves it or sends it back with a note, and only
/// an approved test can go live.
/// </summary>
public static class ReviewStatuses
{
    public const string Draft = "draft";
    public const string Submitted = "submitted";
    public const string ChangesRequested = "changes-requested";
    public const string Approved = "approved";
}

/// <summary>The steps fn_tests_review knows.</summary>
public static class ReviewActions
{
    public const string Submit = "submit";
    public const string Approve = "approve";
    public const string RequestChanges = "request-changes";
}

public static class TestKinds
{
    public const string Full = "full";
    public const string Chapter = "chapter";
    public const string Sectional = "sectional";

    public static readonly IReadOnlyList<string> All = [Full, Chapter, Sectional];

    public static bool IsValid(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class TimingModes
{
    public const string Overall = "overall";
    public const string Sectional = "sectional";

    public static bool IsValid(string? value) => value is Overall or Sectional;
}

/// <summary>Who may take a test: anyone, the buyers of its series, or the students of chosen batches.</summary>
public static class AccessModes
{
    public const string Free = "free";
    public const string Series = "series";
    public const string Batches = "batches";

    public static bool IsValid(string? value) => value is Free or Series or Batches;
}

/// <summary>When a student sees the score and the rank of a finished attempt.</summary>
public static class ResultsPolicies
{
    public const string Immediate = "immediate";
    public const string AfterWindow = "after_window";
    public const string Manual = "manual";

    public static bool IsValid(string? value) => value is Immediate or AfterWindow or Manual;
}

public static class TestLanguages
{
    public const string English = "en";
    public const string Hindi = "hi";

    public static readonly IReadOnlyList<string> All = [English, Hindi];

    public static bool IsValid(string? value) => value is English or Hindi;
}

public static class TestLimits
{
    public const int MinNameLength = 3;
    public const int MaxNameLength = 150;
    public const int MinDurationMinutes = 5;
    public const int MaxDurationMinutes = 600;
    public const int MaxSections = 12;
    public const int MaxQuestionsPerSection = 300;
    public const int MaxSectionNameLength = 80;
    public const int MaxTabSwitchLimit = 20;

    /// <summary>The years and papers the database accepts for a test made from an earlier exam.</summary>
    public const int MinExamYear = 1950;
    public const int MaxExamYear = 2100;
    public const int MaxPaperNo = 9;
    public const int MaxAttempts = 10;
    public const int MaxBatchIds = 50;
    public const int MaxReviewNoteLength = 1000;

    /// <summary>Most questions that can be added to a test in one call.</summary>
    public const int MaxAddQuestionIds = 500;

    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 100;

    /// <summary>How long after the end a submit is still accepted. The database default; kept here for the access check.</summary>
    public const int DefaultSubmitGraceSeconds = 30;
}
