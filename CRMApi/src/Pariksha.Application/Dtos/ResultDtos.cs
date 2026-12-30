using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

// The shapes below are the ones in the React app's types/result.ts and the leaderboard part of types/student.ts.

public sealed record ResultSectionDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public decimal Score { get; init; }
    public decimal MaxScore { get; init; }

    /// <summary>The average score of every student who took this test, in the same section.</summary>
    public decimal BatchAverage { get; init; }

    public int Correct { get; init; }
    public int Partial { get; init; }
    public int Wrong { get; init; }
    public int Skipped { get; init; }
    public int TimeSeconds { get; init; }
}

public sealed record ResultTopicDto
{
    public string Subject { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;
    public int Correct { get; init; }

    /// <summary>Every question on this topic in the test, answered or not.</summary>
    public int Total { get; init; }

    /// <summary>Percentage 0 to 100: correct out of total.</summary>
    public decimal Accuracy { get; init; }
}

/// <summary>
/// One question as the student sees it in the review: the paper as that student saw it (options in their order, lettered
/// from the top), their answer, the right answer and the solution. The right answer and the solution are empty when the
/// test does not show answers.
/// </summary>
public sealed record ReviewQuestionDto
{
    public Guid Id { get; init; }

    /// <summary>The place in the paper the student met it, from 1.</summary>
    public int Number { get; init; }

    public Guid SectionId { get; init; }
    public string Subject { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Difficulty { get; init; } = string.Empty;
    public AttemptMarkingDto Marking { get; init; } = new();
    public RichTextDto Stem { get; init; } = new();
    public IReadOnlyList<QuestionOptionDto> Options { get; init; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? PassageId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public QuestionFigureDto? Figure { get; init; }

    /// <summary>The language of the text. Questions are stored in English only for now.</summary>
    public string Language { get; init; } = "en";

    /// <summary>The letters of the right options, as the student saw them.</summary>
    public IReadOnlyList<string> CorrectKeys { get; init; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NumericAnswerDto? NumericAnswer { get; init; }

    /// <summary>Other answers that were accepted, in the letters the student saw. Left out when there are none or the answers are hidden.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<AlternateAnswerDto>? AlternateAnswers { get; init; }

    /// <summary>The question was dropped: everyone got its marks. False when the answers are hidden: the marks of a question left blank can
    /// still show it, but never which option is right.</summary>
    public bool MarksToAll { get; init; }

    public RichTextDto Solution { get; init; } = new();

    /// <summary>What the student chose, as the student saw the letters. Empty when nothing was chosen.</summary>
    public IReadOnlyList<string> YourKeys { get; init; } = [];

    public string YourNumeric { get; init; } = string.Empty;

    /// <summary>correct, partial, wrong or skipped.</summary>
    public string Outcome { get; init; } = string.Empty;

    /// <summary>Marks this question gave: positive, negative or zero.</summary>
    public decimal Marks { get; init; }

    public int TimeSeconds { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? BookmarkId { get; init; }
}

/// <summary>The full report of one submitted attempt.</summary>
public sealed record ResultReportDto
{
    public Guid AttemptId { get; init; }
    public Guid TestId { get; init; }
    public string TestName { get; init; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? SeriesId { get; init; }

    public string SeriesLabel { get; init; } = string.Empty;

    /// <summary>For the "back" link, for example "JEE Main 2027 Test Series".</summary>
    public string SeriesName { get; init; } = string.Empty;

    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset SubmittedAt { get; init; }

    /// <summary>student, timeout or tab-limit. Anything but "student" was done by the system.</summary>
    public string SubmitReason { get; init; } = "student";

    public int TabSwitchCount { get; init; }
    public int DurationMinutes { get; init; }
    public int TimeTakenSeconds { get; init; }

    public decimal Score { get; init; }
    public decimal MaxScore { get; init; }

    /// <summary>Marks added by right answers, and marks taken off by wrong ones (a positive number). Gained minus lost is the score.</summary>
    public decimal MarksGained { get; init; }

    public decimal MarksLost { get; init; }

    /// <summary>Among the first attempts of every student who took the test. A second sitting gets the place it would have had.</summary>
    public int Rank { get; init; }

    public int TotalStudents { get; init; }
    public decimal Percentile { get; init; }

    /// <summary>Percentage 0 to 100: right answers out of questions attempted.</summary>
    public decimal Accuracy { get; init; }

    public int TotalQuestions { get; init; }
    public int Attempted { get; init; }
    public int Correct { get; init; }
    public int Partial { get; init; }
    public int Wrong { get; init; }
    public int Skipped { get; init; }

    public IReadOnlyList<ResultSectionDto> Sections { get; init; } = [];
    public IReadOnlyList<ResultTopicDto> StrongTopics { get; init; } = [];
    public IReadOnlyList<ResultTopicDto> WeakTopics { get; init; } = [];
    public IReadOnlyList<ReviewQuestionDto> Questions { get; init; } = [];
    public IReadOnlyList<AttemptPassageDto> Passages { get; init; } = [];
}

public sealed record ReportIssueRequest
{
    /// <summary>wrong-key, wrong-solution, unclear, typo or other.</summary>
    public string Category { get; init; } = string.Empty;

    /// <summary>10 to 1000 characters.</summary>
    public string Note { get; init; } = string.Empty;
}

// ---------------------------------------------------------------- Leaderboard

public sealed record LeaderboardEntryDto
{
    public int Rank { get; init; }

    /// <summary>Initials only when the student has not agreed to show their name. Always the full name for yourself.</summary>
    public string DisplayName { get; init; } = string.Empty;

    public string City { get; init; } = string.Empty;
    public decimal Score { get; init; }
    public bool IsYou { get; init; }
}

public sealed record LeaderboardYouDto
{
    public int Rank { get; init; }
    public decimal Score { get; init; }
    public decimal MaxScore { get; init; }
    public decimal Percentile { get; init; }
}

public sealed record LeaderboardViewDto
{
    public Guid TestId { get; init; }

    /// <summary>For example "JEE Main 2027 · Full Test 07".</summary>
    public string TestName { get; init; } = string.Empty;

    /// <summary>all-india, my-batch or my-city.</summary>
    public string Scope { get; init; } = string.Empty;

    public int TotalStudents { get; init; }
    public LeaderboardYouDto You { get; init; } = new();
    public IReadOnlyList<LeaderboardEntryDto> Top { get; init; } = [];

    /// <summary>The students just above and below you, when they are not already in the top list.</summary>
    public IReadOnlyList<LeaderboardEntryDto> Near { get; init; } = [];
}
