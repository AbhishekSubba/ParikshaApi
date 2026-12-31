using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

// The shapes below are the ones in the React app's types/admin.ts (dashboard and analytics).

public sealed record AttentionItemDto
{
    public string Id { get; init; } = string.Empty;

    /// <summary>import-errors, reported-questions, test-incomplete or draft-tests.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>The number the sentence is about: failed rows, reports, missing questions or draft tests.</summary>
    public int Count { get; init; }

    /// <summary>A test name or a person's name, when the sentence needs one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Subject { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Section { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? OpensAt { get; init; }

    /// <summary>The page of the React app that fixes it.</summary>
    public string To { get; init; } = string.Empty;
}

public sealed record AttemptsPerDayDto
{
    public DateOnly Date { get; init; }
    public int Attempts { get; init; }
}

public sealed record AdminDashboardDto
{
    public int ActiveStudents { get; init; }
    public int JoinedThisMonth { get; init; }
    public int TestsThisWeek { get; init; }
    public int LiveNow { get; init; }
    public int Scheduled { get; init; }

    /// <summary>0 to 100.</summary>
    public decimal AttemptRate { get; init; }

    /// <summary>Percentage points against the week before.</summary>
    public decimal AttemptRateChange { get; init; }

    /// <summary>Zero for a role that may not see revenue.</summary>
    public decimal RevenueThisMonth { get; init; }

    public int NewEnrolments { get; init; }
    public IReadOnlyList<AdminTestRowDto> UpcomingTests { get; init; } = [];
    public IReadOnlyList<AttentionItemDto> Attention { get; init; } = [];
    public IReadOnlyList<AttemptsPerDayDto> AttemptsPerDay { get; init; } = [];
}

public sealed record ScoreBucketDto
{
    public decimal From { get; init; }
    public decimal To { get; init; }
    public int Count { get; init; }
}

public sealed record SubjectAverageDto
{
    public string Name { get; init; } = string.Empty;
    public decimal Average { get; init; }
    public decimal Max { get; init; }
}

public sealed record HardQuestionDto
{
    public Guid QuestionId { get; init; }

    /// <summary>Position in the paper as the author arranged it.</summary>
    public int Number { get; init; }

    public string StemShort { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;

    /// <summary>0 to 100.</summary>
    public decimal CorrectPercent { get; init; }

    public int AverageTimeSeconds { get; init; }
}

public sealed record TestAnalyticsDto
{
    public Guid TestId { get; init; }
    public string TestName { get; init; } = string.Empty;
    public DateOnly HeldOn { get; init; }
    public int Registered { get; init; }
    public int Attempted { get; init; }
    public decimal TotalMarks { get; init; }
    public decimal AverageScore { get; init; }
    public decimal MedianScore { get; init; }
    public decimal HighestScore { get; init; }
    public string TopperName { get; init; } = string.Empty;
    public string TopperCity { get; init; } = string.Empty;
    public int MedianTimeSeconds { get; init; }
    public int DurationMinutes { get; init; }
    public IReadOnlyList<ScoreBucketDto> Distribution { get; init; } = [];
    public IReadOnlyList<SubjectAverageDto> SubjectAverages { get; init; } = [];
    public IReadOnlyList<HardQuestionDto> Hardest { get; init; } = [];
}

// ---------------------------------------------------------------- Reports about questions and corrections

public sealed record QuestionIssueDto
{
    public Guid Id { get; init; }
    public Guid QuestionId { get; init; }

    /// <summary>For example "Q-10482".</summary>
    public string QuestionCode { get; init; } = string.Empty;

    public string StemPreview { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;
    public string TestName { get; init; } = string.Empty;

    /// <summary>wrong-key, wrong-solution, unclear, typo or other.</summary>
    public string Category { get; init; } = string.Empty;

    public string Note { get; init; } = string.Empty;
    public string StudentName { get; init; } = string.Empty;

    /// <summary>open or resolved.</summary>
    public string Status { get; init; } = string.Empty;

    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>GET /admin/question-issues. The query string.</summary>
public sealed class QuestionIssueQuery
{
    /// <summary>open or resolved. Empty or "all" for both.</summary>
    public string? Status { get; set; }

    /// <summary>wrong-key, wrong-solution, unclear, typo or other. Empty or "all" for every kind.</summary>
    public string? Category { get; set; }

    public int? Page { get; set; }
    public int? PageSize { get; set; }
}

/// <summary>
/// POST /admin/questions/{id}/correct-key. Give the new correct letters for a choice question, or the new answer (and
/// optionally the tolerance) for a numerical one. To change only the other accepted answers, or to drop the question, leave the main
/// answer out: it stays as it is. The reason is kept with the correction.
/// </summary>
public sealed record CorrectKeyRequest
{
    /// <summary>The question's own letters, as in the question editor.</summary>
    public IReadOnlyList<string>? CorrectKeys { get; init; }

    public double? NumericAnswer { get; init; }

    /// <summary>Left out: the tolerance stays as it is.</summary>
    public double? NumericTolerance { get; init; }

    /// <summary>The other answers to accept, replacing the ones there are. An empty list removes them. Left out: they stay.</summary>
    public IReadOnlyList<AlternateAnswerDto>? AlternateAnswers { get; init; }

    /// <summary>True drops the question: everyone gets its full marks. Left out: it stays as it is.</summary>
    public bool? MarksToAll { get; init; }

    /// <summary>
    /// The solution that goes with the new answer. It is saved together with the answer, so students never read one that names the old
    /// answer. Left out: it stays as it is.
    /// </summary>
    public RichTextDto? Solution { get; init; }

    /// <summary>10 to 500 characters.</summary>
    public string Reason { get; init; } = string.Empty;
}

public sealed record CorrectKeyResponse
{
    public Guid CorrectionId { get; init; }

    /// <summary>How many attempts are being scored again.</summary>
    public int AttemptsToRescore { get; init; }

    /// <summary>True when the new scores are already saved. False when they are being worked out in the background.</summary>
    public bool Finished { get; init; }
}

public sealed record RescoreResponse
{
    /// <summary>How many attempts were scored again. Zero while the work is queued.</summary>
    public int Rescored { get; init; }

    /// <summary>True when the work was handed to the background and is not finished yet.</summary>
    public bool Queued { get; init; }
}

public sealed record PublishResultsResponse
{
    public Guid TestId { get; init; }
}
