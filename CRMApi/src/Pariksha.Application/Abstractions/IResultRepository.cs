using Pariksha.Domain.Attempts;
using Pariksha.Domain.Content;
using Pariksha.Domain.Results;

namespace Pariksha.Application.Abstractions;

/// <summary>
/// Everything about results that lives in the database: scoring, the report of one attempt, ranks and the leaderboard,
/// saved questions, reports about questions, and the correction of an answer key. As in the attempt repository, the
/// time is always passed in.
/// </summary>
public interface IResultRepository
{
    // ------------------------------------------------------------------ Scoring

    /// <summary>The answer key and marking of a test. Only the server reads this.</summary>
    Task<IReadOnlyList<ResultKeyRow>> GetKeyAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken);

    Task<SaveResultRow> SaveAsync(Guid tenantId, Guid attemptId, ScoreCard card, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Submitted attempts that still have no score. Looks across institutes.</summary>
    Task<IReadOnlyList<UnscoredAttemptRecord>> GetUnscoredAsync(DateTimeOffset now, int limit, CancellationToken cancellationToken);

    // ------------------------------------------------------------------ The report

    /// <summary>One attempt with its test and totals. Pass the student to see only their own attempts, or null for a system call.</summary>
    Task<ResultSummaryRecord?> GetSummaryAsync(Guid tenantId, Guid attemptId, Guid? studentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ResultReviewRow>> GetReviewAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken);

    Task<IReadOnlyList<AttemptSectionResultRow>> GetAttemptSectionsAsync(Guid tenantId, Guid attemptId, CancellationToken cancellationToken);

    Task<IReadOnlyList<AttemptQuestionResultRow>> GetAttemptQuestionsAsync(Guid tenantId, Guid attemptId, CancellationToken cancellationToken);

    Task<IReadOnlyList<SectionAverageRecord>> GetSectionAveragesAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken);

    /// <summary>Rank, size of the group and percentile of an attempt among the first attempts of a scope.</summary>
    Task<PositionRow> GetPositionAsync(Guid tenantId, Guid attemptId, string scope, CancellationToken cancellationToken);

    Task<IReadOnlyList<BookmarkIdRow>> GetBookmarkIdsAsync(Guid tenantId, Guid studentId, Guid testId, CancellationToken cancellationToken);

    // ------------------------------------------------------------------ Leaderboard

    Task<BoardSummaryRow> GetBoardSummaryAsync(Guid tenantId, Guid testId, Guid studentId, string scope, CancellationToken cancellationToken);

    Task<IReadOnlyList<BoardRow>> GetBoardRowsAsync(Guid tenantId, Guid testId, Guid studentId, string scope, int top, int around, CancellationToken cancellationToken);

    // ------------------------------------------------------------------ Saved questions and reports

    Task<AddBookmarkRow> AddBookmarkAsync(Guid tenantId, Guid studentId, Guid attemptId, Guid questionId, int questionNumber, CancellationToken cancellationToken);

    Task<IReadOnlyList<StudentBookmarkRecord>> GetBookmarksAsync(Guid tenantId, Guid studentId, CancellationToken cancellationToken);

    /// <summary>How many bookmarks were removed: 0 when it was not there, or was already removed.</summary>
    Task<int> RemoveBookmarkAsync(Guid tenantId, Guid studentId, Guid bookmarkId, CancellationToken cancellationToken);

    /// <summary>ok, not_found, hidden or not_in_attempt.</summary>
    Task<string> CreateIssueAsync(Guid tenantId, Guid studentId, Guid attemptId, Guid questionId, string category, string note, CancellationToken cancellationToken);

    Task<IReadOnlyList<QuestionIssueRecord>> GetIssuesAsync(Guid tenantId, string? status, string? category, IReadOnlyCollection<Guid>? subjectIds, int offset, int limit, CancellationToken cancellationToken);

    /// <summary>ok or not_found.</summary>
    Task<string> ResolveIssueAsync(Guid tenantId, Guid issueId, Guid userId, IReadOnlyCollection<Guid>? subjectIds, DateTimeOffset now, CancellationToken cancellationToken);

    // ------------------------------------------------------------------ Corrections

    /// <summary>Alternates, marksToAll and solutionHtml (already cleaned): null leaves them as they are. With one of them given, the main answer may be null and stays.</summary>
    Task<CorrectKeyRow> CorrectKeyAsync(
        Guid tenantId,
        Guid questionId,
        Guid userId,
        IReadOnlyList<string>? correctKeys,
        double? numericAnswer,
        double? numericTolerance,
        IReadOnlyList<AlternateAnswer>? alternates,
        bool? marksToAll,
        string? solutionHtml,
        string reason,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    /// <summary>The submitted attempts to score again: every one of a test, or every one on a test that uses a question.</summary>
    Task<IReadOnlyList<RescoreTargetRecord>> GetRescoreTargetsAsync(Guid tenantId, Guid? testId, Guid? questionId, CancellationToken cancellationToken);

    Task UpdateCorrectionProgressAsync(Guid tenantId, Guid correctionId, int rescored, bool finished, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>ok, not_found or not_finished.</summary>
    Task<string> PublishResultsAsync(Guid tenantId, Guid testId, DateTimeOffset now, CancellationToken cancellationToken);
}
