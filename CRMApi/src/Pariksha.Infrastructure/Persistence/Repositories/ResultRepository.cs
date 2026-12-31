using System.Text.Json;
using Pariksha.Application.Abstractions;
using Pariksha.Domain.Content;
using Pariksha.Domain.Results;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class ResultRepository : IResultRepository
{
    // fn_results_save reads these camelCase keys.
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly IDbExecutor _db;

    public ResultRepository(IDbExecutor db)
    {
        _db = db;
    }

    // ------------------------------------------------------------------ Scoring

    public Task<IReadOnlyList<ResultKeyRow>> GetKeyAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken) =>
        _db.QueryAsync<ResultKeyRow>(
            DbScope.ForTenant(tenantId),
            "fn_results_key",
            new { tenantId, testId },
            cancellationToken);

    public async Task<SaveResultRow> SaveAsync(Guid tenantId, Guid attemptId, ScoreCard card, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var summary = JsonSerializer.Serialize(
            new
            {
                score = card.Score,
                maxScore = card.MaxScore,
                marksGained = card.MarksGained,
                marksLost = card.MarksLost,
                totalQuestions = card.TotalQuestions,
                attempted = card.Attempted,
                correct = card.Correct,
                partial = card.Partial,
                wrong = card.Wrong,
                skipped = card.Skipped,
                accuracy = card.Accuracy,
            },
            Json);

        var sections = JsonSerializer.Serialize(
            card.Sections.Select(section => new
            {
                sectionId = section.SectionId,
                score = section.Score,
                maxScore = section.MaxScore,
                correct = section.Correct,
                partial = section.Partial,
                wrong = section.Wrong,
                skipped = section.Skipped,
                timeSeconds = section.TimeSeconds,
            }),
            Json);

        var questions = JsonSerializer.Serialize(
            card.Questions.Select(question => new
            {
                questionId = question.QuestionId,
                sectionId = question.SectionId,
                outcome = question.Outcome,
                marks = question.Marks,
                counted = question.Counted,
                timeSeconds = question.TimeSeconds,
                selectedKeys = question.SelectedKeys,
                numericText = question.NumericText,
            }),
            Json);

        var row = await _db.QueryFirstOrDefaultAsync<SaveResultRow>(
            DbScope.ForTenant(tenantId),
            "fn_results_save",
            new { tenantId, attemptId, summary, sections, questions, now },
            cancellationToken);

        return row ?? throw new InvalidOperationException("fn_results_save returned no row.");
    }

    public Task<IReadOnlyList<UnscoredAttemptRecord>> GetUnscoredAsync(DateTimeOffset now, int limit, CancellationToken cancellationToken) =>
        _db.QueryAsync<UnscoredAttemptRecord>(
            DbScope.Platform,
            "fn_results_unscored",
            new { now, limit },
            cancellationToken);

    // ------------------------------------------------------------------ The report

    public Task<ResultSummaryRecord?> GetSummaryAsync(Guid tenantId, Guid attemptId, Guid? studentId, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<ResultSummaryRecord>(
            DbScope.ForTenant(tenantId),
            "fn_results_summary",
            new { tenantId, attemptId, studentId },
            cancellationToken);

    public Task<IReadOnlyList<ResultReviewRow>> GetReviewAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken) =>
        _db.QueryAsync<ResultReviewRow>(
            DbScope.ForTenant(tenantId),
            "fn_results_review",
            new { tenantId, testId },
            cancellationToken);

    public Task<IReadOnlyList<AttemptSectionResultRow>> GetAttemptSectionsAsync(Guid tenantId, Guid attemptId, CancellationToken cancellationToken) =>
        _db.QueryAsync<AttemptSectionResultRow>(
            DbScope.ForTenant(tenantId),
            "fn_results_attempt_sections",
            new { tenantId, attemptId },
            cancellationToken);

    public Task<IReadOnlyList<AttemptQuestionResultRow>> GetAttemptQuestionsAsync(Guid tenantId, Guid attemptId, CancellationToken cancellationToken) =>
        _db.QueryAsync<AttemptQuestionResultRow>(
            DbScope.ForTenant(tenantId),
            "fn_results_attempt_questions",
            new { tenantId, attemptId },
            cancellationToken);

    public Task<IReadOnlyList<SectionAverageRecord>> GetSectionAveragesAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken) =>
        _db.QueryAsync<SectionAverageRecord>(
            DbScope.ForTenant(tenantId),
            "fn_results_section_averages",
            new { tenantId, testId },
            cancellationToken);

    public async Task<PositionRow> GetPositionAsync(Guid tenantId, Guid attemptId, string scope, CancellationToken cancellationToken)
    {
        var row = await _db.QueryFirstOrDefaultAsync<PositionRow>(
            DbScope.ForTenant(tenantId),
            "fn_results_position",
            new { tenantId, attemptId, scope },
            cancellationToken);

        return row ?? throw new InvalidOperationException("fn_results_position returned no row.");
    }

    public Task<IReadOnlyList<BookmarkIdRow>> GetBookmarkIdsAsync(Guid tenantId, Guid studentId, Guid testId, CancellationToken cancellationToken) =>
        _db.QueryAsync<BookmarkIdRow>(
            DbScope.ForTenant(tenantId),
            "fn_results_bookmark_ids",
            new { tenantId, studentId, testId },
            cancellationToken);

    // ------------------------------------------------------------------ Leaderboard

    public async Task<BoardSummaryRow> GetBoardSummaryAsync(Guid tenantId, Guid testId, Guid studentId, string scope, CancellationToken cancellationToken)
    {
        var row = await _db.QueryFirstOrDefaultAsync<BoardSummaryRow>(
            DbScope.ForTenant(tenantId),
            "fn_results_board_summary",
            new { tenantId, testId, studentId, scope },
            cancellationToken);

        return row ?? throw new InvalidOperationException("fn_results_board_summary returned no row.");
    }

    public Task<IReadOnlyList<BoardRow>> GetBoardRowsAsync(Guid tenantId, Guid testId, Guid studentId, string scope, int top, int around, CancellationToken cancellationToken) =>
        _db.QueryAsync<BoardRow>(
            DbScope.ForTenant(tenantId),
            "fn_results_board_rows",
            new { tenantId, testId, studentId, scope, top, around },
            cancellationToken);

    // ------------------------------------------------------------------ Saved questions and reports

    public async Task<AddBookmarkRow> AddBookmarkAsync(Guid tenantId, Guid studentId, Guid attemptId, Guid questionId, int questionNumber, CancellationToken cancellationToken)
    {
        var row = await _db.QueryFirstOrDefaultAsync<AddBookmarkRow>(
            DbScope.ForTenant(tenantId),
            "fn_bookmarks_add",
            new { tenantId, studentId, attemptId, questionId, questionNumber },
            cancellationToken);

        return row ?? throw new InvalidOperationException("fn_bookmarks_add returned no row.");
    }

    public Task<IReadOnlyList<StudentBookmarkRecord>> GetBookmarksAsync(Guid tenantId, Guid studentId, CancellationToken cancellationToken) =>
        _db.QueryAsync<StudentBookmarkRecord>(
            DbScope.ForTenant(tenantId),
            "fn_bookmarks_list",
            new { tenantId, studentId },
            cancellationToken);

    public Task<int> RemoveBookmarkAsync(Guid tenantId, Guid studentId, Guid bookmarkId, CancellationToken cancellationToken) =>
        _db.ScalarAsync<int>(
            DbScope.ForTenant(tenantId),
            "fn_bookmarks_remove",
            new { tenantId, studentId, id = bookmarkId },
            cancellationToken);

    public Task<string> CreateIssueAsync(Guid tenantId, Guid studentId, Guid attemptId, Guid questionId, string category, string note, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_issues_create",
            new { tenantId, studentId, attemptId, questionId, category, note },
            cancellationToken);

    public Task<IReadOnlyList<QuestionIssueRecord>> GetIssuesAsync(
        Guid tenantId,
        string? status,
        string? category,
        IReadOnlyCollection<Guid>? subjectIds,
        int offset,
        int limit,
        CancellationToken cancellationToken) =>
        _db.QueryAsync<QuestionIssueRecord>(
            DbScope.ForTenant(tenantId),
            "fn_issues_list",
            new { tenantId, status, category, subjectIds = subjectIds?.ToArray(), offset, limit },
            cancellationToken);

    public Task<string> ResolveIssueAsync(Guid tenantId, Guid issueId, Guid userId, IReadOnlyCollection<Guid>? subjectIds, DateTimeOffset now, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_issues_resolve",
            new { tenantId, issueId, userId, subjectIds = subjectIds?.ToArray(), now },
            cancellationToken);

    // ------------------------------------------------------------------ Corrections

    public async Task<CorrectKeyRow> CorrectKeyAsync(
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
        CancellationToken cancellationToken)
    {
        var row = await _db.QueryFirstOrDefaultAsync<CorrectKeyRow>(
            DbScope.ForTenant(tenantId),
            "fn_questions_correct_key",
            new { tenantId, questionId, userId, correctKeys = correctKeys?.ToArray(), numericAnswer, numericTolerance, reason, now, alternateAnswers = alternates is null ? null : AlternateAnswers.ToJson(alternates), marksToAll, solutionHtml },
            cancellationToken);

        return row ?? throw new InvalidOperationException("fn_questions_correct_key returned no row.");
    }

    public Task<IReadOnlyList<RescoreTargetRecord>> GetRescoreTargetsAsync(Guid tenantId, Guid? testId, Guid? questionId, CancellationToken cancellationToken) =>
        _db.QueryAsync<RescoreTargetRecord>(
            DbScope.ForTenant(tenantId),
            "fn_results_rescore_targets",
            new { tenantId, testId, questionId },
            cancellationToken);

    public Task UpdateCorrectionProgressAsync(Guid tenantId, Guid correctionId, int rescored, bool finished, DateTimeOffset now, CancellationToken cancellationToken) =>
        _db.ExecuteAsync(
            DbScope.ForTenant(tenantId),
            "fn_corrections_progress",
            new { tenantId, correctionId, rescored, finished, now },
            cancellationToken);

    public Task<string> PublishResultsAsync(Guid tenantId, Guid testId, DateTimeOffset now, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_tests_publish_results",
            new { tenantId, testId, now },
            cancellationToken);
}
