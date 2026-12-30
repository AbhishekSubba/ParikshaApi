using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

// The shapes below are the ones in the React app's types/attempt.ts.

public sealed record BriefSectionDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public int QuestionCount { get; init; }

    /// <summary>For "answer any 5 of 10": how many answers count, the first ones in the order of the paper. Left out when all of them do.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxAttemptQuestions { get; init; }
}

/// <summary>One line of "Marking and timing". Wrong is zero or negative.</summary>
public sealed record MarkingLineDto
{
    /// <summary>single, multiple, numerical or passage.</summary>
    public string Type { get; init; } = string.Empty;

    public decimal Correct { get; init; }
    public decimal Wrong { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? PartialPerOption { get; init; }

    /// <summary>The sections this line is about. Only set when the test marks the same type in more than one way.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Sections { get; init; }
}

/// <summary>Everything the instructions screen shows. <c>Reason</c> is the one field the React type does not have yet.</summary>
public sealed record TestBriefDto
{
    public Guid TestId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string SeriesLabel { get; init; } = string.Empty;
    public DateTimeOffset? OpensAt { get; init; }
    public int DurationMinutes { get; init; }
    public int TotalQuestions { get; init; }
    public decimal TotalMarks { get; init; }
    public string TimingMode { get; init; } = string.Empty;
    public IReadOnlyList<BriefSectionDto> Sections { get; init; } = [];
    public IReadOnlyList<MarkingLineDto> Marking { get; init; } = [];
    public bool WarnOnTabSwitch { get; init; }
    public int TabSwitchLimit { get; init; }
    public IReadOnlyList<string> Languages { get; init; } = [];

    /// <summary>True when a new attempt can start, or a running one can be picked up.</summary>
    public bool CanStart { get; init; }

    /// <summary>Why not, when CanStart is false: not_open_yet, closed, not_entitled, limit_reached or no_questions. "ok" otherwise.</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>The running attempt, or else the latest finished one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? AttemptId { get; init; }

    /// <summary>True when the student has finished an attempt and none is running.</summary>
    public bool Finished { get; init; }
}

public sealed record StartAttemptRequest
{
    /// <summary>en or hi.</summary>
    public string Language { get; init; } = "en";
}

public sealed record StartAttemptResponse
{
    public Guid AttemptId { get; init; }
}

/// <summary>
/// What the student has answered on one question. The keys are the letters the student SAW. When the test shuffles its
/// options these are not the question's own letters.
/// </summary>
public sealed record AttemptAnswerDto
{
    public Guid QuestionId { get; init; }

    public IReadOnlyList<string> SelectedKeys { get; init; } = [];

    /// <summary>For numerical questions, as typed.</summary>
    public string NumericText { get; init; } = string.Empty;

    /// <summary>not-visited, not-answered, answered, marked or answered-marked.</summary>
    public string Status { get; init; } = "not-visited";

    public int TimeSpentSeconds { get; init; }

    /// <summary>
    /// Optional. Number each save upward and send it here: when two saves reach the server in the wrong order, the
    /// higher number wins. Left out, the save simply replaces what is stored. Not sent back.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? Seq { get; init; }
}

public sealed record SaveAnswersRequest
{
    /// <summary>Only the answers that changed since the last save.</summary>
    public IReadOnlyList<AttemptAnswerDto> Answers { get; init; } = [];

    public int TabSwitchCount { get; init; }
}

public sealed record SaveAnswersResponse
{
    public DateTimeOffset SavedAt { get; init; }
}

public sealed record SubmitAttemptRequest
{
    /// <summary>Every answer, so the result is right even if an earlier save was lost.</summary>
    public IReadOnlyList<AttemptAnswerDto> Answers { get; init; } = [];

    public int TabSwitchCount { get; init; }

    /// <summary>student, timeout or tab-limit.</summary>
    public string Reason { get; init; } = "student";
}

public sealed record SubmitAttemptResponse
{
    public Guid AttemptId { get; init; }
    public DateTimeOffset SubmittedAt { get; init; }
}

public sealed record AttemptMarkingDto
{
    public decimal Correct { get; init; }

    /// <summary>Zero or negative.</summary>
    public decimal Wrong { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? PartialPerOption { get; init; }
}

/// <summary>A question as the student sees it. There is no correct answer, no solution and no numeric answer in it.</summary>
public sealed record AttemptQuestionDto
{
    public Guid Id { get; init; }

    /// <summary>Position in the whole test, from 1.</summary>
    public int Number { get; init; }

    public Guid SectionId { get; init; }
    public string Type { get; init; } = string.Empty;
    public RichTextDto Stem { get; init; } = new();

    /// <summary>Lettered A, B, C from the top, in the order this student sees them.</summary>
    public IReadOnlyList<QuestionOptionDto> Options { get; init; } = [];

    public AttemptMarkingDto Marking { get; init; } = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? PassageId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public QuestionFigureDto? Figure { get; init; }

    /// <summary>The language this text is in. Questions are stored in English only for now.</summary>
    public string Language { get; init; } = "en";
}

public sealed record AttemptSectionDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public IReadOnlyList<Guid> QuestionIds { get; init; } = [];

    /// <summary>For "answer any 5 of 10": how many answers count, the first ones in the order of the paper. Left out when all of them do.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxAttemptQuestions { get; init; }
}

public sealed record AttemptPassageDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public RichTextDto Body { get; init; } = new();
}

public sealed record AttemptSessionDto
{
    public Guid AttemptId { get; init; }
    public Guid TestId { get; init; }
    public string TestName { get; init; } = string.Empty;
    public string SeriesLabel { get; init; } = string.Empty;
    public DateTimeOffset StartedAt { get; init; }

    /// <summary>When the server will end the test.</summary>
    public DateTimeOffset DeadlineAt { get; init; }

    /// <summary>The server clock when this answer was made, so the browser can correct its own.</summary>
    public DateTimeOffset ServerNow { get; init; }

    public int DurationMinutes { get; init; }
    public string Language { get; init; } = "en";
    public IReadOnlyList<AttemptSectionDto> Sections { get; init; } = [];
    public IReadOnlyList<AttemptQuestionDto> Questions { get; init; } = [];
    public IReadOnlyList<AttemptPassageDto> Passages { get; init; } = [];

    /// <summary>What the server has saved so far.</summary>
    public IReadOnlyList<AttemptAnswerDto> Answers { get; init; } = [];

    public int TabSwitchCount { get; init; }
    public bool WarnOnTabSwitch { get; init; }
    public int TabSwitchLimit { get; init; }
}
