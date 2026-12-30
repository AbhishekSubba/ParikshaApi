namespace Pariksha.Domain.Content;

/// <summary>One line of the taxonomy: a subject with one of its topics. From fn_taxonomy_list.</summary>
public sealed class TaxonomyRow
{
    public string Family { get; init; } = string.Empty;
    public Guid SubjectId { get; init; }
    public string SubjectName { get; init; } = string.Empty;
    public Guid? TopicId { get; init; }
    public string? TopicName { get; init; }
}

/// <summary>A subject. From fn_subjects_create and fn_subjects_get.</summary>
public sealed class SubjectRecord
{
    public Guid Id { get; init; }
    public string Family { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
}

/// <summary>A topic. From fn_topics_create.</summary>
public sealed class TopicRecord
{
    public Guid Id { get; init; }
    public Guid SubjectId { get; init; }
    public string Name { get; init; } = string.Empty;
}

/// <summary>The subject and topic a question names, found by name. TopicId is null when the topic does not exist.</summary>
public sealed class ResolvedTaxonomy
{
    public Guid SubjectId { get; init; }
    public string SubjectName { get; init; } = string.Empty;
    public Guid? TopicId { get; init; }
    public string? TopicName { get; init; }
}

/// <summary>One row of the question bank table. From fn_question_list.</summary>
public sealed class QuestionSummary
{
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
    public long TotalCount { get; init; }
}

/// <summary>The size of the whole bank. From fn_question_counts.</summary>
public sealed class QuestionCounts
{
    public long Total { get; init; }
    public long Published { get; init; }
    public long Draft { get; init; }
    public long Archived { get; init; }
}

/// <summary>A question as the editor loads it. From fn_question_get. Options is a json array.</summary>
public sealed class QuestionRecord
{
    public Guid Id { get; init; }
    public long QuestionNo { get; init; }
    public string Family { get; init; } = string.Empty;
    public string SubjectName { get; init; } = string.Empty;
    public string TopicName { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Difficulty { get; init; } = string.Empty;
    public string StemHtml { get; init; } = string.Empty;
    public string SolutionHtml { get; init; } = string.Empty;
    public decimal MarksCorrect { get; init; }
    public decimal MarksLost { get; init; }
    public double? NumericAnswer { get; init; }
    public double? NumericTolerance { get; init; }
    public string? FigureUrl { get; init; }
    public string? FigureAlt { get; init; }
    public string? FigureCaption { get; init; }
    public string? PassageTitle { get; init; }
    public string? PassageBodyHtml { get; init; }
    public string Status { get; init; } = string.Empty;
    public int UsedInTests { get; init; }
    public DateOnly UpdatedOn { get; init; }
    public string CreatedByName { get; init; } = string.Empty;

    /// <summary>A json array of {key, html, correct}, in display order.</summary>
    public string Options { get; init; } = "[]";

    /// <summary>The other accepted answers, as json. See AlternateAnswers.</summary>
    public string AlternateAnswers { get; init; } = "[]";

    /// <summary>The exam dropped this question: everyone gets its full marks.</summary>
    public bool MarksToAll { get; init; }
}

/// <summary>How a question is used. From fn_question_usage.</summary>
public sealed class QuestionUsage
{
    public int UsedInTests { get; init; }
    public bool IsLocked { get; init; }
}

/// <summary>A subject a teacher is limited to. From fn_teacher_subjects_list.</summary>
public sealed class TeacherSubjectRecord
{
    public Guid SubjectId { get; init; }
    public string Family { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
}

/// <summary>The summary of an import job, without its file. From fn_import_get.</summary>
public sealed class ImportJobRecord
{
    public Guid Id { get; init; }
    public string Kind { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public string SheetName { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public string Status { get; init; } = string.Empty;
    public int TotalRows { get; init; }
    public int ValidRows { get; init; }
    public int ErrorRows { get; init; }
    public int DuplicateRows { get; init; }
    public int? ImportedRows { get; init; }
    public bool ErrorsTruncated { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>One problem found in a sheet. From fn_import_errors.</summary>
public sealed class ImportErrorRecord
{
    public int RowNumber { get; init; }
    public string ColumnName { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string Fix { get; init; } = string.Empty;
}

/// <summary>A sheet taken for saving. From fn_import_claim.</summary>
public sealed class ClaimedImport
{
    public string Kind { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public byte[] FileContent { get; init; } = [];
}
