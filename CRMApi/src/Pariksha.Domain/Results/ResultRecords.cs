namespace Pariksha.Domain.Results;

// Rows the result routines of Module 5 return. Each class matches one routine, column for column.

/// <summary>One question of a test with its answer key and marking. From fn_results_key. This carries the key: it never leaves the server.</summary>
public sealed class ResultKeyRow
{
    public Guid SectionId { get; init; }
    public int SectionOrder { get; init; }
    public string SectionName { get; init; } = string.Empty;

    /// <summary>The limit of "answer any N" in this section, or null.</summary>
    public int? MaxAttemptQuestions { get; init; }

    public int DisplayOrder { get; init; }
    public Guid QuestionId { get; init; }
    public string Type { get; init; } = string.Empty;
    public decimal MarksCorrect { get; init; }

    /// <summary>Marks lost for a wrong answer, a positive number.</summary>
    public decimal MarksNegative { get; init; }

    /// <summary>Marks for a question left unanswered, zero or negative as a rule.</summary>
    public decimal MarksUnattempted { get; init; }

    /// <summary>Set only when the section gives partial marks.</summary>
    public decimal? PartialPerOption { get; init; }

    public double? NumericAnswer { get; init; }
    public double? NumericTolerance { get; init; }
    public string Subject { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;
    public string Difficulty { get; init; } = string.Empty;
    public Guid? PassageId { get; init; }

    /// <summary>A json array of { key, correct } in the author's order.</summary>
    public string Options { get; init; } = "[]";

    /// <summary>The other accepted answers, as json. See AlternateAnswers.</summary>
    public string AlternateAnswers { get; init; } = "[]";

    /// <summary>The exam dropped this question: everyone gets its full marks.</summary>
    public bool MarksToAll { get; init; }
}

/// <summary>One question of a test for the review, with the text and the solution. From fn_results_review.</summary>
public sealed class ResultReviewRow
{
    public Guid SectionId { get; init; }
    public int SectionOrder { get; init; }
    public int DisplayOrder { get; init; }
    public Guid QuestionId { get; init; }
    public string Type { get; init; } = string.Empty;
    public string Difficulty { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;
    public string StemHtml { get; init; } = string.Empty;
    public string SolutionHtml { get; init; } = string.Empty;
    public Guid? PassageId { get; init; }
    public string? PassageTitle { get; init; }
    public string? PassageHtml { get; init; }
    public string? FigureUrl { get; init; }
    public string? FigureAlt { get; init; }
    public string? FigureCaption { get; init; }
    public double? NumericAnswer { get; init; }
    public double? NumericTolerance { get; init; }
    public decimal MarksCorrect { get; init; }
    public decimal MarksNegative { get; init; }
    public decimal? PartialPerOption { get; init; }

    /// <summary>A json array of { key, html, correct } in the author's order.</summary>
    public string Options { get; init; } = "[]";

    /// <summary>The other accepted answers, as json. See AlternateAnswers.</summary>
    public string AlternateAnswers { get; init; } = "[]";

    /// <summary>The exam dropped this question: everyone gets its full marks.</summary>
    public bool MarksToAll { get; init; }
}

/// <summary>The answer of fn_results_save.</summary>
public sealed class SaveResultRow
{
    /// <summary>ok, not_found or not_submitted.</summary>
    public string Code { get; init; } = string.Empty;

    public bool IsRanked { get; init; }
    public Guid? TestId { get; init; }
    public Guid? StudentId { get; init; }
}

/// <summary>A submitted attempt that has no score yet. From fn_results_unscored.</summary>
public sealed class UnscoredAttemptRecord
{
    public Guid TenantId { get; init; }

    /// <summary>The id of the platform's own row, as the database names it.</summary>
    public Guid PlatformId { init => TenantId = value; }

    public Guid AttemptId { get; init; }
}

/// <summary>An attempt with its test and, when it is scored, its totals. From fn_results_summary. The score columns are null until it is scored.</summary>
public sealed class ResultSummaryRecord
{
    public Guid AttemptId { get; init; }
    public Guid TestId { get; init; }
    public Guid StudentId { get; init; }
    public string TestName { get; init; } = string.Empty;
    public Guid? SeriesId { get; init; }
    public string SeriesLabel { get; init; } = string.Empty;
    public string SeriesName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? SubmitReason { get; init; }
    public string Language { get; init; } = "en";
    public int AttemptNo { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset? SubmittedAt { get; init; }
    public int TabSwitchCount { get; init; }
    public int DurationMinutes { get; init; }
    public long PaperSeed { get; init; }
    public bool ShuffleQuestions { get; init; }
    public bool ShuffleOptions { get; init; }
    public bool ShowAnswersAfterTest { get; init; }

    /// <summary>False while the test's results policy keeps the result back.</summary>
    public bool ResultsVisible { get; init; }

    public bool Scored { get; init; }
    public bool IsRanked { get; init; }
    public decimal? Score { get; init; }
    public decimal? MaxScore { get; init; }
    public decimal? MarksGained { get; init; }
    public decimal? MarksLost { get; init; }
    public int? TotalQuestions { get; init; }
    public int? Attempted { get; init; }
    public int? Correct { get; init; }
    public int? Partial { get; init; }
    public int? Wrong { get; init; }
    public int? Skipped { get; init; }
    public decimal? Accuracy { get; init; }
    public int? TimeTakenSeconds { get; init; }

    public bool IsSubmitted => Status == "submitted";
}

/// <summary>The average of a section over every student who took the test. From fn_results_section_averages.</summary>
public sealed class SectionAverageRecord
{
    public Guid SectionId { get; init; }
    public decimal Average { get; init; }
}

/// <summary>Where one attempt stands among a group. From fn_results_position.</summary>
public sealed class PositionRow
{
    /// <summary>ok, no_result, no_city or no_batch.</summary>
    public string Code { get; init; } = string.Empty;

    public int Rank { get; init; }
    public int Total { get; init; }
    public decimal Percentile { get; init; }
}

/// <summary>The head of a leaderboard. From fn_results_board_summary.</summary>
public sealed class BoardSummaryRow
{
    /// <summary>ok, not_found, no_result, no_city or no_batch.</summary>
    public string Code { get; init; } = string.Empty;

    public string TestName { get; init; } = string.Empty;
    public string SeriesLabel { get; init; } = string.Empty;
    public bool ResultsVisible { get; init; }
    public int Rank { get; init; }
    public int Total { get; init; }
    public decimal Score { get; init; }
    public decimal MaxScore { get; init; }
    public decimal Percentile { get; init; }
}

/// <summary>One line of a leaderboard. From fn_results_board_rows. The name is shown in full only if the student allows it.</summary>
public sealed class BoardRow
{
    public int Rank { get; init; }
    public Guid StudentId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public decimal Score { get; init; }
    public bool ShowName { get; init; }
    public bool IsYou { get; init; }
}

/// <summary>The saved score of one section of an attempt. From fn_results_attempt_sections.</summary>
public sealed class AttemptSectionResultRow
{
    public Guid SectionId { get; init; }
    public string Name { get; init; } = string.Empty;
    public int DisplayOrder { get; init; }
    public decimal Score { get; init; }
    public decimal MaxScore { get; init; }
    public int Correct { get; init; }
    public int Partial { get; init; }
    public int Wrong { get; init; }
    public int Skipped { get; init; }
    public int TimeSeconds { get; init; }
}

/// <summary>The saved result of one question of an attempt. From fn_results_attempt_questions. SelectedKeys are the question's own letters.</summary>
public sealed class AttemptQuestionResultRow
{
    public Guid QuestionId { get; init; }
    public Guid SectionId { get; init; }
    public string Outcome { get; init; } = string.Empty;
    public decimal Marks { get; init; }
    public bool Counted { get; init; }
    public int TimeSeconds { get; init; }
    public string[] SelectedKeys { get; init; } = [];
    public string NumericText { get; init; } = string.Empty;
}

/// <summary>A bookmark of a question. From fn_results_bookmark_ids.</summary>
public sealed class BookmarkIdRow
{
    public Guid QuestionId { get; init; }
    public Guid BookmarkId { get; init; }
}

// ---------------------------------------------------------------- The student's home

/// <summary>A series the student holds. From fn_me_series_subscriptions.</summary>
public sealed class StudentSeriesRecord
{
    public Guid SeriesId { get; init; }
    public string Name { get; init; } = string.Empty;
    public DateTimeOffset ValidUntil { get; init; }
}

/// <summary>A test as the student's own screens list it. From fn_me_tests. Score and percentile are null while they are not shown.</summary>
public sealed class StudentTestRecord
{
    public Guid Id { get; init; }
    public Guid? SeriesId { get; init; }
    public string SeriesLabel { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;

    /// <summary>upcoming, live, in-progress or completed.</summary>
    public string Status { get; init; } = string.Empty;

    public DateTimeOffset? OpensAt { get; init; }
    public int DurationMinutes { get; init; }
    public decimal TotalMarks { get; init; }
    public Guid? AttemptId { get; init; }
    public decimal? Score { get; init; }
    public decimal? Percentile { get; init; }
}

/// <summary>The percentile of one test the student sat. From fn_me_percentiles.</summary>
public sealed class PercentilePointRecord
{
    public Guid TestId { get; init; }
    public DateTimeOffset SubmittedAt { get; init; }
    public decimal Percentile { get; init; }
}

/// <summary>The test a student is in the middle of. From fn_me_running.</summary>
public sealed class RunningAttemptRecord
{
    public Guid AttemptId { get; init; }
    public Guid TestId { get; init; }
    public string TestName { get; init; } = string.Empty;
    public int Answered { get; init; }
    public int TotalQuestions { get; init; }
    public int MinutesLeft { get; init; }
}

/// <summary>A day, in India time, on which the student submitted a test. From fn_me_active_days.</summary>
public sealed class ActiveDayRow
{
    public DateOnly Day { get; init; }
}

public sealed class StudentBookmarkRecord
{
    public Guid Id { get; init; }
    public Guid QuestionId { get; init; }
    public string QuestionType { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;
    public string StemText { get; init; } = string.Empty;
    public string SolutionHtml { get; init; } = string.Empty;
    public string TestName { get; init; } = string.Empty;
    public int QuestionNumber { get; init; }
    public string Outcome { get; init; } = string.Empty;
    public double? NumericAnswer { get; init; }

    /// <summary>A json array of { key, html } of the correct options, in the author's order.</summary>
    public string CorrectOptions { get; init; } = "[]";

    /// <summary>The other accepted answers, as json: { html: [...] } for options, { answer, tolerance } for a number.</summary>
    public string AlternateAnswers { get; init; } = "[]";
}

/// <summary>The answer of fn_bookmarks_add.</summary>
public sealed class AddBookmarkRow
{
    /// <summary>ok, not_found, hidden or not_in_attempt.</summary>
    public string Code { get; init; } = string.Empty;

    public Guid? Id { get; init; }
}

public sealed class StudentProfileRecord
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public string? BatchName { get; init; }
    public string QuestionLanguage { get; init; } = "en";
    public bool WhatsappReminders { get; init; }
    public bool ShowNameOnLeaderboard { get; init; }
    public bool WeeklyEmail { get; init; }
}

// ---------------------------------------------------------------- Staff

public sealed class QuestionIssueRecord
{
    public Guid Id { get; init; }
    public Guid QuestionId { get; init; }
    public long QuestionNo { get; init; }
    public string StemPreview { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;
    public string TestName { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Note { get; init; } = string.Empty;
    public string StudentName { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; }
    public long TotalCount { get; init; }
}

/// <summary>The answer of fn_questions_correct_key.</summary>
public sealed class CorrectKeyRow
{
    /// <summary>ok, not_found, not_locked, invalid_keys or no_change.</summary>
    public string Code { get; init; } = string.Empty;

    public Guid? CorrectionId { get; init; }
    public int AttemptsToRescore { get; init; }
}

/// <summary>An attempt to score again after a correction. From fn_results_rescore_targets.</summary>
public sealed class RescoreTargetRecord
{
    public Guid AttemptId { get; init; }
    public Guid TestId { get; init; }
}

public sealed class DashboardRow
{
    public int ActiveStudents { get; init; }
    public int JoinedThisMonth { get; init; }
    public int TestsThisWeek { get; init; }
    public int LiveNow { get; init; }
    public int Scheduled { get; init; }
    public decimal AttemptRate { get; init; }
    public decimal AttemptRatePrev { get; init; }
    public decimal RevenueThisMonth { get; init; }
    public int NewEnrolments { get; init; }
}

/// <summary>What needs attention. From fn_admin_attention.</summary>
public sealed class AttentionRow
{
    public int FailedImportRows { get; init; }
    public int ReportedQuestions { get; init; }
    public Guid? IncompleteTestId { get; init; }
    public string? IncompleteTestName { get; init; }
    public int? IncompleteMissing { get; init; }
    public string? IncompleteSection { get; init; }
    public DateTimeOffset? IncompleteOpensAt { get; init; }
    public int DraftCount { get; init; }
    public string? DraftLatestBy { get; init; }
}

public sealed class AttemptsPerDayRow
{
    public DateOnly Day { get; init; }
    public int Attempts { get; init; }
}

/// <summary>The headline numbers of a finished test. From fn_analytics_summary.</summary>
public sealed class AnalyticsSummaryRow
{
    /// <summary>ok, not_found, not_finished or no_batch.</summary>
    public string Code { get; init; } = string.Empty;

    public string TestName { get; init; } = string.Empty;
    public DateOnly HeldOn { get; init; }
    public int Registered { get; init; }
    public int Attempted { get; init; }
    public decimal TotalMarks { get; init; }
    public decimal AverageScore { get; init; }
    public decimal MedianScore { get; init; }
    public decimal HighestScore { get; init; }
    public string? TopperName { get; init; }
    public string? TopperCity { get; init; }
    public int MedianTimeSeconds { get; init; }
    public int DurationMinutes { get; init; }
}

public sealed class ScoreRangeRow
{
    public decimal Lowest { get; init; }
    public decimal Highest { get; init; }
}

public sealed class DistributionRow
{
    public int Bucket { get; init; }
    public int Students { get; init; }
}

public sealed class SubjectAverageRow
{
    public string Name { get; init; } = string.Empty;
    public decimal Average { get; init; }
    public decimal MaxScore { get; init; }
}

public sealed class HardQuestionRow
{
    public Guid QuestionId { get; init; }
    public int Number { get; init; }
    public string StemShort { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;
    public decimal CorrectPercent { get; init; }
    public int AverageTimeSeconds { get; init; }
}
