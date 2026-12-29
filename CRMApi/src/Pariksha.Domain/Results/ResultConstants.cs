namespace Pariksha.Domain.Results;

/// <summary>How one question went. The same four words as the React app's QuestionOutcome, and the database check.</summary>
public static class QuestionOutcomes
{
    public const string Correct = "correct";

    /// <summary>A multiple-correct question that was only partly right, in a section that gives partial marks.</summary>
    public const string Partial = "partial";

    public const string Wrong = "wrong";
    public const string Skipped = "skipped";
}

/// <summary>The kinds of question the scorer knows. A passage question is marked like a single-answer one.</summary>
public static class ScoredQuestionTypes
{
    public const string Single = "single";
    public const string Multiple = "multiple";
    public const string Numerical = "numerical";
    public const string Passage = "passage";
}

/// <summary>Where a leaderboard looks. The same words as the React app's LeaderboardScope.</summary>
public static class LeaderboardScopes
{
    public const string AllIndia = "all-india";
    public const string MyBatch = "my-batch";
    public const string MyCity = "my-city";

    public static bool IsValid(string? value) => value is AllIndia or MyBatch or MyCity;
}

/// <summary>What a student may tell the institute about a question.</summary>
public static class IssueCategories
{
    public const string WrongKey = "wrong-key";
    public const string WrongSolution = "wrong-solution";
    public const string Unclear = "unclear";
    public const string Typo = "typo";
    public const string Other = "other";

    public const int NoteMinLength = 10;
    public const int NoteMaxLength = 1000;

    public static bool IsValid(string? value) => value is WrongKey or WrongSolution or Unclear or Typo or Other;
}

public static class IssueStatuses
{
    public const string Open = "open";
    public const string Resolved = "resolved";

    public static bool IsValid(string? value) => value is Open or Resolved;
}

/// <summary>When a student sees the result of a test. The same three words as the test form.</summary>
public static class ResultPolicies
{
    public const string Immediate = "immediate";
    public const string AfterWindow = "after_window";
    public const string Manual = "manual";
}

/// <summary>Numbers that keep a leaderboard, a correction and a list small.</summary>
public static class ResultLimits
{
    /// <summary>The first rows of a leaderboard.</summary>
    public const int LeaderboardTop = 5;

    /// <summary>Rows shown above and below the student.</summary>
    public const int LeaderboardAround = 1;

    public const int CorrectionReasonMinLength = 10;
    public const int CorrectionReasonMaxLength = 500;

    /// <summary>Attempts scored in one go by the sweep.</summary>
    public const int SweepBatchSize = 200;

    public const int IssuePageSize = 20;
    public const int IssueMaxPageSize = 100;
    public const int DashboardDays = 14;
    public const int TrendPoints = 7;
    public const int HardestQuestions = 8;
    public const int StemPreviewLength = 180;
}
