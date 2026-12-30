using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

/// <summary>Rich text as HTML. The same shape as the React app's RichText.</summary>
public sealed record RichTextDto
{
    public string Html { get; init; } = string.Empty;
}

/// <summary>Marks for a right answer and for a wrong one. Wrong is zero or negative, as in the React app.</summary>
public sealed record MarkingSchemeDto
{
    public decimal Correct { get; init; }
    public decimal Wrong { get; init; }
}

public sealed record QuestionOptionDto
{
    /// <summary>A, B, C or D.</summary>
    public string Key { get; init; } = string.Empty;
    public RichTextDto Text { get; init; } = new();
}

public sealed record NumericAnswerDto
{
    public double Value { get; init; }

    /// <summary>Absolute tolerance. 0 means an exact match.</summary>
    public double Tolerance { get; init; }
}

/// <summary>One more accepted answer: Keys for a question with options, Numeric for a numerical one.</summary>
public sealed record AlternateAnswerDto
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? Keys { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NumericAnswerDto? Numeric { get; init; }
}

public sealed record QuestionFigureDto
{
    public string Src { get; init; } = string.Empty;
    public string Alt { get; init; } = string.Empty;
    public string? Caption { get; init; }
}

public sealed record PassageDraftDto
{
    public string Title { get; init; } = string.Empty;
    public RichTextDto Body { get; init; } = new();
}

/// <summary>A question being written. The same shape as the React app's QuestionInput, for a new question and for an edit.</summary>
public sealed record QuestionInputDto
{
    /// <summary>jee, neet, upsc, ssc or banking.</summary>
    public string Exam { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;

    /// <summary>single, multiple, numerical or passage.</summary>
    public string Type { get; init; } = string.Empty;

    /// <summary>easy, medium or hard.</summary>
    public string Difficulty { get; init; } = string.Empty;
    public RichTextDto Stem { get; init; } = new();

    /// <summary>Four options for single, multiple and passage questions. Empty for numerical.</summary>
    public IReadOnlyList<QuestionOptionDto> Options { get; init; } = [];
    public IReadOnlyList<string> CorrectKeys { get; init; } = [];
    public NumericAnswerDto? NumericAnswer { get; init; }
    public RichTextDto Solution { get; init; } = new();
    public MarkingSchemeDto Marking { get; init; } = new();
    public QuestionFigureDto? Figure { get; init; }

    /// <summary>Only for passage questions.</summary>
    public PassageDraftDto? Passage { get; init; }

    /// <summary>
    /// Other answers the key accepts, as some official keys do ("A or B"), at most five. Left out on an edit: it stays as it is.
    /// </summary>
    public IReadOnlyList<AlternateAnswerDto>? AlternateAnswers { get; init; }

    /// <summary>The exam dropped this question: everyone gets its full marks. Left out on an edit: it stays as it is.</summary>
    public bool? MarksToAll { get; init; }
}

/// <summary>POST /admin/questions and PUT /admin/questions/{id}</summary>
public sealed record SaveQuestionRequest
{
    public QuestionInputDto? Question { get; init; }

    /// <summary>draft keeps it private to teachers. published lets tests use it.</summary>
    public string Status { get; init; } = string.Empty;
}

/// <summary>A question as loaded for editing. The same shape as the React app's QuestionDetail, plus code.</summary>
public sealed record QuestionDetailDto
{
    public Guid Id { get; init; }

    /// <summary>What teachers see and say, for example Q-10482.</summary>
    public string Code { get; init; } = string.Empty;
    public string Exam { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Difficulty { get; init; } = string.Empty;
    public RichTextDto Stem { get; init; } = new();
    public IReadOnlyList<QuestionOptionDto> Options { get; init; } = [];
    public IReadOnlyList<string> CorrectKeys { get; init; } = [];
    public NumericAnswerDto? NumericAnswer { get; init; }
    public RichTextDto Solution { get; init; } = new();
    public MarkingSchemeDto Marking { get; init; } = new();
    public QuestionFigureDto? Figure { get; init; }
    public PassageDraftDto? Passage { get; init; }

    /// <summary>Other answers the key accepts. Empty for most questions.</summary>
    public IReadOnlyList<AlternateAnswerDto> AlternateAnswers { get; init; } = [];

    /// <summary>The exam dropped this question: everyone gets its full marks.</summary>
    public bool MarksToAll { get; init; }

    public string Status { get; init; } = string.Empty;
    public int UsedInTests { get; init; }

    /// <summary>
    /// Students have attempted a test with this question, so its answer is locked. Saving another answer makes a new question; an Admin
    /// can correct the answer of this one with correct-key.
    /// </summary>
    public bool Answered { get; init; }

    public DateOnly UpdatedAt { get; init; }
    public string CreatedBy { get; init; } = string.Empty;

    /// <summary>
    /// Set when this save made a new question because the old one's answer was locked. The id above is the
    /// new question and this is the one it replaces, which is now archived.
    /// </summary>
    public Guid? Replaces { get; init; }
}

/// <summary>One row of the question bank table. The same shape as the React app's QuestionListItem, plus code.</summary>
public sealed record QuestionListItemDto
{
    public Guid Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string StemPreview { get; init; } = string.Empty;
    public string Exam { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string Topic { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Difficulty { get; init; } = string.Empty;
    public MarkingSchemeDto Marking { get; init; } = new();
    public int UsedInTests { get; init; }
    public DateOnly UpdatedAt { get; init; }
    public string Status { get; init; } = string.Empty;
}

public sealed record QuestionBankCountsDto
{
    public long Total { get; init; }
    public long Published { get; init; }
    public long Draft { get; init; }

    /// <summary>Always 0. There is no review step yet. The React app expects the field.</summary>
    public long InReview { get; init; }
    public long Archived { get; init; }
}

public sealed record QuestionBankPageDto
{
    public IReadOnlyList<QuestionListItemDto> Items { get; init; } = [];
    public long Total { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }

    /// <summary>Counts for the whole bank, not just the filtered rows.</summary>
    public QuestionBankCountsDto Counts { get; init; } = new();
}

/// <summary>GET /admin/questions. The query string of the React app's QuestionQuery.</summary>
public sealed class QuestionQuery
{
    public string? Exam { get; set; }
    public string? Subject { get; set; }
    public string? Topic { get; set; }
    public string? Type { get; set; }
    public string? Difficulty { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
    public int? Page { get; set; }
    public int? PageSize { get; set; }
}

/// <summary>POST /admin/questions/bulk</summary>
public sealed record BulkQuestionRequest
{
    public IReadOnlyList<Guid> Ids { get; init; } = [];

    /// <summary>archive, duplicate or change-topic.</summary>
    public string Action { get; init; } = string.Empty;

    /// <summary>For change-topic.</summary>
    public string? Subject { get; init; }

    /// <summary>For change-topic.</summary>
    public string? Topic { get; init; }
}

public sealed record BulkQuestionResultDto
{
    public int Affected { get; init; }
}
