using Pariksha.Application.Common;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Abstractions;

public sealed record OptionWrite(string Key, string Html, bool Correct, int Order);

public sealed record PassageWrite(string Title, string BodyHtml);

/// <summary>Everything the database needs to save a question. Rich text is cleaned and the plain text is worked out.</summary>
public sealed record QuestionWrite(
    string Family,
    Guid SubjectId,
    Guid TopicId,
    string Type,
    string Difficulty,
    string StemHtml,
    string StemText,
    string StemHash,
    string SolutionHtml,
    decimal Marks,
    decimal Negative,
    double? NumericAnswer,
    double? NumericTolerance,
    string? FigureUrl,
    string? FigureAlt,
    string? FigureCaption,
    string Status,
    IReadOnlyList<OptionWrite> Options,
    PassageWrite? Passage,
    IReadOnlyList<AlternateAnswer>? Alternates = null,
    bool MarksToAll = false);

public sealed record QuestionFilter(
    string? Family,
    string? Subject,
    string? Topic,
    string? Type,
    string? Difficulty,
    string? Status,
    string? Search,
    int Offset,
    int Limit);

public sealed record QuestionPageResult(IReadOnlyList<QuestionSummary> Items, long Total);

public interface IQuestionRepository
{
    /// <summary>One page of the bank. Total is the number of matching questions, not the number on the page.</summary>
    Task<QuestionPageResult> ListAsync(Guid tenantId, QuestionFilter filter, CancellationToken cancellationToken);

    Task<QuestionCounts> GetCountsAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<QuestionRecord?> GetAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>How a question is used. Null for an unknown question.</summary>
    Task<QuestionUsage?> GetUsageAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Saves a new question. When supersedesId is given, that question is archived in the same transaction.
    /// Fails with QUESTION_INCOMPLETE when a published question has the wrong number of correct options.
    /// </summary>
    Task<Result> CreateAsync(Guid tenantId, Guid userId, Guid id, QuestionWrite question, Guid passageId, Guid? copiedFromId, Guid? supersedesId, CancellationToken cancellationToken);

    /// <summary>Fails with QUESTION_NOT_FOUND, QUESTION_LOCKED or QUESTION_INCOMPLETE.</summary>
    Task<Result> UpdateAsync(Guid tenantId, Guid userId, Guid id, QuestionWrite question, Guid newPassageId, CancellationToken cancellationToken);

    /// <summary>Returns how many questions were found.</summary>
    Task<int> ArchiveAsync(Guid tenantId, Guid userId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Moves questions to a subject and topic by name inside each question's exam group. Returns how many moved.</summary>
    Task<int> ChangeTopicAsync(Guid tenantId, Guid userId, IReadOnlyCollection<Guid> ids, string subject, string topic, CancellationToken cancellationToken);

    /// <summary>Copies questions as drafts. newIds holds one id for each id, in the same order. Returns how many copies were made.</summary>
    Task<int> DuplicateAsync(Guid tenantId, Guid userId, IReadOnlyList<Guid> ids, IReadOnlyList<Guid> newIds, CancellationToken cancellationToken);

    /// <summary>True when the question is in a test that waits for an Admin, is approved, scheduled or live.</summary>
    Task<bool> IsInCheckedTestAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetSubjectIdsAsync(Guid tenantId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Which of these stem hashes already belong to a question of the institute.</summary>
    Task<IReadOnlySet<string>> GetExistingStemHashesAsync(Guid tenantId, IReadOnlyCollection<string> hashes, CancellationToken cancellationToken);
}
