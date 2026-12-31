namespace Pariksha.Domain.Attempts;

/// <summary>One attempt with what the test screen needs about its test. From fn_attempts_get.</summary>
public sealed class AttemptRecord
{
    public Guid AttemptId { get; init; }
    public Guid TestId { get; init; }
    public Guid StudentId { get; init; }
    public string TestName { get; init; } = string.Empty;
    public string SeriesLabel { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string Language { get; init; } = string.Empty;
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset DeadlineAt { get; init; }
    public DateTimeOffset? SubmittedAt { get; init; }
    public string? SubmitReason { get; init; }
    public int AttemptNo { get; init; }
    public int DurationMinutes { get; init; }
    public string TimingMode { get; init; } = string.Empty;
    public int TabSwitchCount { get; init; }
    public bool WarnOnTabSwitch { get; init; }
    public int TabSwitchLimit { get; init; }
    public bool ShuffleQuestions { get; init; }
    public bool ShuffleOptions { get; init; }
    public int SubmitGraceSeconds { get; init; }

    /// <summary>Seeds the order of the questions and options of this attempt. See PaperShuffle.</summary>
    public long PaperSeed { get; init; }

    public bool IsSubmitted => Status == AttemptStatuses.Submitted;
}

/// <summary>What the "before you begin" screen needs about a test and one student. From fn_attempts_brief.</summary>
public sealed class AttemptBriefRecord
{
    public Guid TestId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string SeriesLabel { get; init; } = string.Empty;
    public DateTimeOffset? OpensAt { get; init; }
    public DateTimeOffset? ClosesAt { get; init; }
    public int DurationMinutes { get; init; }
    public int TotalQuestions { get; init; }
    public decimal TotalMarks { get; init; }
    public string TimingMode { get; init; } = string.Empty;
    public bool WarnOnTabSwitch { get; init; }
    public int TabSwitchLimit { get; init; }
    public string[] Languages { get; init; } = [];
    public int MaxAttempts { get; init; }

    /// <summary>not_open, open or closed, at the moment of the call.</summary>
    public string WindowState { get; init; } = string.Empty;

    public int AttemptsUsed { get; init; }
    public Guid? RunningAttemptId { get; init; }
    public Guid? LastAttemptId { get; init; }
}

/// <summary>A section with the number of questions it really holds. From fn_attempts_brief_sections.</summary>
public sealed class BriefSectionRecord
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public int DisplayOrder { get; init; }
    public int QuestionCount { get; init; }

    /// <summary>For "answer any 5 of 10": how many answers count. Null when all of them do.</summary>
    public int? MaxAttemptQuestions { get; init; }
}

/// <summary>
/// What each question of a test carries once the marking is settled. From fn_attempts_marking.
/// MarksNegative is the marks lost for a wrong answer, a positive number.
/// </summary>
public sealed class MarkingRecord
{
    public Guid SectionId { get; init; }
    public int SectionOrder { get; init; }
    public int DisplayOrder { get; init; }
    public Guid QuestionId { get; init; }
    public string Type { get; init; } = string.Empty;
    public decimal MarksCorrect { get; init; }
    public decimal MarksNegative { get; init; }
    public decimal? PartialPerOption { get; init; }
}

/// <summary>
/// One question of the paper, in the author's order. From fn_attempts_paper. There is no answer key in here, and
/// there must never be one: this record is what goes to the student's browser.
/// </summary>
public sealed class PaperRow
{
    public Guid SectionId { get; init; }
    public string SectionName { get; init; } = string.Empty;
    public int SectionOrder { get; init; }
    public int DisplayOrder { get; init; }
    public Guid QuestionId { get; init; }
    public string Type { get; init; } = string.Empty;
    public string StemHtml { get; init; } = string.Empty;
    public Guid? PassageId { get; init; }
    public string? PassageTitle { get; init; }
    public string? PassageHtml { get; init; }
    public string? FigureUrl { get; init; }
    public string? FigureAlt { get; init; }
    public string? FigureCaption { get; init; }

    /// <summary>A json array of { key, html } in the author's order.</summary>
    public string Options { get; init; } = "[]";

    public decimal MarksCorrect { get; init; }
    public decimal MarksNegative { get; init; }
    public decimal? PartialPerOption { get; init; }

    /// <summary>For "answer any 5 of 10" in its section: how many answers count. Null when all of them do.</summary>
    public int? MaxAttemptQuestions { get; init; }
}

/// <summary>One saved answer of an attempt. From fn_attempts_answers.</summary>
public sealed class SavedAnswerRecord
{
    public Guid QuestionId { get; init; }

    /// <summary>The letters the student saw, not the question's own.</summary>
    public string[] SelectedKeys { get; init; } = [];

    public string NumericText { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public int TimeSpentSeconds { get; init; }
}

/// <summary>The answer of fn_attempts_start.</summary>
public sealed class StartRow
{
    /// <summary>ok, resumed, running_expired, not_found, not_open, closed, limit_reached, empty or language.</summary>
    public string Code { get; init; } = string.Empty;

    public Guid? AttemptId { get; init; }
    public DateTimeOffset? DeadlineAt { get; init; }
    public int? GraceSeconds { get; init; }
}

/// <summary>The answer of fn_attempts_save_answers.</summary>
public sealed class SaveRow
{
    /// <summary>ok, not_found, submitted, ended or unknown_question.</summary>
    public string Code { get; init; } = string.Empty;

    public DateTimeOffset? SavedAt { get; init; }
}

/// <summary>The answer of fn_attempts_submit.</summary>
public sealed class SubmitRow
{
    /// <summary>ok, not_found or unknown_question.</summary>
    public string Code { get; init; } = string.Empty;

    public DateTimeOffset? SubmittedAt { get; init; }

    /// <summary>True only for the call that did the submitting. Scoring starts from that call alone.</summary>
    public bool NewlySubmitted { get; init; }

    public Guid? TestId { get; init; }
    public Guid? StudentId { get; init; }
}

/// <summary>An attempt whose time is long gone. From fn_attempts_expired.</summary>
public sealed class ExpiredAttemptRecord
{
    public Guid AttemptId { get; init; }
    public Guid TenantId { get; init; }

    /// <summary>The id of the platform's own row, as the database names it.</summary>
    public Guid PlatformId { init => TenantId = value; }
}
