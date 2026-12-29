using Pariksha.Application.Common;
using Pariksha.Domain.Assessment;

namespace Pariksha.Application.Abstractions;

public sealed record TestFilter(string? Status, Guid? SeriesId, string? Search, int Offset, int Limit);

public sealed record TestPageResult(IReadOnlyList<TestRow> Items, long Total);

/// <summary>How one type of question is marked in a section. Negative is a positive number of marks taken off.</summary>
public sealed record SectionRuleWrite(
    string QuestionType,
    decimal MarksCorrect,
    decimal MarksNegative,
    decimal UnattemptedMarks,
    bool PartialMarking,
    decimal? PartialMarksPerOption);

public sealed record SectionWrite(
    Guid Id,
    string Name,
    string SubjectName,
    int DisplayOrder,
    int QuestionCount,
    int? DurationMinutes,
    int? MaxAttemptQuestions,
    IReadOnlyList<SectionRuleWrite> Rules,
    IReadOnlyList<Guid> QuestionIds);

/// <summary>A test as the database saves it: the header, the sections with their rules and questions, and the batches.</summary>
public sealed record TestWrite(
    Guid Id,
    bool IsNew,
    Guid? SeriesId,
    string ExamCode,
    string Name,
    string Kind,
    int DurationMinutes,
    int QuestionCount,
    decimal TotalMarks,
    string Status,
    DateTimeOffset? OpensAt,
    DateTimeOffset? ClosesAt,
    bool EndAtWindowClose,
    string AccessMode,
    IReadOnlyList<string> Languages,
    string TimingMode,
    bool ShuffleQuestions,
    bool ShuffleOptions,
    bool WarnOnTabSwitch,
    int TabSwitchLimit,
    bool ShowAnswersAfterTest,
    bool AllowPause,
    int MaxAttempts,
    string ResultsPolicy,
    IReadOnlyList<SectionWrite> Sections,
    IReadOnlyList<Guid> BatchIds);

public interface ITestRepository
{
    /// <summary>One page, live tests first. Total is the number of matching tests, not the number on the page.</summary>
    Task<TestPageResult> ListAsync(Guid tenantId, TestFilter filter, CancellationToken cancellationToken);

    Task<TestRecord?> GetAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<TestSectionRecord>> GetSectionsAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<TestQuestionRecord>> GetQuestionsAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetBatchIdsAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>The questions of the institute among these ids. An id that is not found is left out.</summary>
    Task<IReadOnlyList<QuestionInfo>> GetQuestionInfoAsync(Guid tenantId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Fails with TEST_NOT_FOUND, TEST_LOCKED or a validation error on exam.</summary>
    Task<Result> SaveAsync(Guid tenantId, Guid userId, TestWrite test, CancellationToken cancellationToken);

    /// <summary>
    /// Appends questions to sections. The two lists line up: question i goes into section i. Fails with
    /// TEST_NOT_FOUND or TEST_LOCKED.
    /// </summary>
    Task<Result> AddQuestionsAsync(
        Guid tenantId,
        Guid userId,
        Guid testId,
        IReadOnlyList<Guid> sectionIds,
        IReadOnlyList<Guid> questionIds,
        string status,
        CancellationToken cancellationToken);

    /// <summary>Whether a student may start a test, and how they get in. Null for an unknown test.</summary>
    Task<TestAccessContext?> GetAccessContextAsync(Guid tenantId, Guid testId, Guid studentId, CancellationToken cancellationToken);

    /// <summary>Saves the live and closed statuses that time has brought, for every institute. Returns what changed.</summary>
    Task<IReadOnlyList<TestStatusChange>> SyncStatusAsync(CancellationToken cancellationToken);
}
