namespace Pariksha.Domain.Assessment;

/// <summary>One row of the tests table. From fn_tests_list. Status is what the test is right now.</summary>
public sealed class TestRow
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public Guid? SeriesId { get; init; }
    public string? SeriesName { get; init; }
    public string ExamCode { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset? OpensAt { get; init; }
    public int DurationMinutes { get; init; }
    public int TotalQuestions { get; init; }
    public int AddedQuestions { get; init; }
    public int Registered { get; init; }
    public string? UpdatedByName { get; init; }
    public string ReviewStatus { get; init; } = ReviewStatuses.Draft;
    public long TotalCount { get; init; }

    /// <summary>The year and paper of the earlier exam this test was made from, if it was.</summary>
    public int? ExamYear { get; init; }
    public int? PaperNo { get; init; }
}

/// <summary>A test's own fields. From fn_tests_get. Status is what it is now, StoredStatus is what the database holds.</summary>
public sealed class TestRecord
{
    public Guid Id { get; init; }
    public Guid? SeriesId { get; init; }
    public string? SeriesName { get; init; }
    public string ExamCode { get; init; } = string.Empty;
    public string Family { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string? InstructionsHtml { get; init; }
    public int DurationMinutes { get; init; }
    public int QuestionCount { get; init; }
    public decimal TotalMarks { get; init; }
    public string Status { get; init; } = string.Empty;
    public string StoredStatus { get; init; } = string.Empty;
    public DateTimeOffset? OpensAt { get; init; }
    public DateTimeOffset? ClosesAt { get; init; }
    public bool EndAtWindowClose { get; init; }
    public string AccessMode { get; init; } = string.Empty;
    public string[] Languages { get; init; } = [];
    public string TimingMode { get; init; } = string.Empty;
    public bool ShuffleQuestions { get; init; }
    public bool ShuffleOptions { get; init; }
    public bool WarnOnTabSwitch { get; init; }
    public int TabSwitchLimit { get; init; }
    public bool ShowAnswersAfterTest { get; init; }
    public bool AllowPause { get; init; }
    public int MaxAttempts { get; init; }
    public int SubmitGraceSeconds { get; init; }
    public string ResultsPolicy { get; init; } = string.Empty;
    public int Registered { get; init; }
    public string? UpdatedByName { get; init; }
    public string ReviewStatus { get; init; } = ReviewStatuses.Draft;
    public string? ReviewNote { get; init; }
    public string? ReviewedByName { get; init; }
    public DateTimeOffset? SubmittedAt { get; init; }

    /// <summary>The year and paper of the earlier exam this test was made from, if it was.</summary>
    public int? ExamYear { get; init; }
    public int? PaperNo { get; init; }
}

/// <summary>A section of a test. From fn_tests_sections.</summary>
public sealed class TestSectionRecord
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string SubjectName { get; init; } = string.Empty;
    public int DisplayOrder { get; init; }
    public int QuestionCount { get; init; }
    public int? DurationMinutes { get; init; }
    public int? MaxAttemptQuestions { get; init; }
}

/// <summary>How one type of question is marked in a section. From fn_tests_section_rules. MarksNegative is positive.</summary>
public sealed class SectionRuleRecord
{
    public Guid SectionId { get; init; }
    public string QuestionType { get; init; } = string.Empty;
    public decimal MarksCorrect { get; init; }
    public decimal MarksNegative { get; init; }
    public decimal UnattemptedMarks { get; init; }
    public bool PartialMarking { get; init; }
    public decimal? PartialMarksPerOption { get; init; }
}

/// <summary>A question in a test, as a row of the builder's table. From fn_tests_questions.</summary>
public sealed class TestQuestionRecord
{
    public Guid SectionId { get; init; }
    public int DisplayOrder { get; init; }
    public Guid Id { get; init; }
    public long QuestionNo { get; init; }
    public string StemPreview { get; init; } = string.Empty;
    public string Family { get; init; } = string.Empty;
    public string SubjectName { get; init; } = string.Empty;
    public string TopicName { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Difficulty { get; init; } = string.Empty;
    public decimal MarksCorrect { get; init; }
    public decimal MarksLost { get; init; }
    public int UsedInTests { get; init; }
    public DateOnly UpdatedOn { get; init; }
    public string Status { get; init; } = string.Empty;
}

/// <summary>What the service needs to know about a question to put it in a test. From fn_tests_question_info.</summary>
public sealed class QuestionInfo
{
    public Guid Id { get; init; }
    public string Family { get; init; } = string.Empty;
    public string SubjectName { get; init; } = string.Empty;
    public string TopicName { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
}

/// <summary>A test whose stored status was brought up to date by the background job. From fn_tests_sync_status.</summary>
public sealed class TestStatusChange
{
    public Guid TestId { get; init; }
    public Guid TenantId { get; init; }

    /// <summary>The id of the platform's own row, as the database names it.</summary>
    public Guid PlatformId { init => TenantId = value; }

    public string NewStatus { get; init; } = string.Empty;
}

/// <summary>Everything the access check needs about one test and one student. From fn_tests_access_context.</summary>
public sealed class TestAccessContext
{
    public Guid TestId { get; init; }
    public Guid? SeriesId { get; init; }
    public string AccessMode { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTimeOffset? OpensAt { get; init; }
    public DateTimeOffset? ClosesAt { get; init; }
    public int DurationMinutes { get; init; }
    public bool EndAtWindowClose { get; init; }
    public int MaxAttempts { get; init; }
    public int SubmitGraceSeconds { get; init; }
    public bool IsFree { get; init; }
    public DateTimeOffset? SubscriptionValidUntil { get; init; }
    public bool InBatch { get; init; }
}
