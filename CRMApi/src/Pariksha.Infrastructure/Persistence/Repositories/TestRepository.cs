using System.Text.Json;
using Npgsql;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Assessment;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class TestRepository : ITestRepository
{
    private const string ListRoutine = "fn_tests_list";

    private const string SaveRoutine =
        "fn_tests_save";

    // The routine reads these keys (snake_case) from the sections it is given.
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private readonly IDbExecutor _db;

    public TestRepository(IDbExecutor db)
    {
        _db = db;
    }

    public async Task<TestPageResult> ListAsync(Guid tenantId, TestFilter filter, CancellationToken cancellationToken)
    {
        var scope = DbScope.ForTenant(tenantId);
        var rows = await _db.QueryAsync<TestRow>(scope, ListRoutine, ListParameters(tenantId, filter, filter.Offset, filter.Limit), cancellationToken);

        if (rows.Count > 0)
        {
            return new TestPageResult(rows, rows[0].TotalCount);
        }

        if (filter.Offset == 0)
        {
            return new TestPageResult(rows, 0);
        }

        // A page past the end has no rows, so there is no row to read the total from. Ask for the first row instead.
        var first = await _db.QueryAsync<TestRow>(scope, ListRoutine, ListParameters(tenantId, filter, 0, 1), cancellationToken);
        return new TestPageResult(rows, first.Count > 0 ? first[0].TotalCount : 0);
    }

    public Task<TestRecord?> GetAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<TestRecord>(
            DbScope.ForTenant(tenantId),
            "fn_tests_get",
            new { tenantId, id },
            cancellationToken);

    public Task<IReadOnlyList<TestSectionRecord>> GetSectionsAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryAsync<TestSectionRecord>(
            DbScope.ForTenant(tenantId),
            "fn_tests_sections",
            new { tenantId, testId = id },
            cancellationToken);

    public Task<IReadOnlyList<TestQuestionRecord>> GetQuestionsAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryAsync<TestQuestionRecord>(
            DbScope.ForTenant(tenantId),
            "fn_tests_questions",
            new { tenantId, testId = id },
            cancellationToken);

    public Task<IReadOnlyList<Guid>> GetBatchIdsAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryAsync<Guid>(
            DbScope.ForTenant(tenantId),
            "fn_tests_batch_ids",
            new { tenantId, testId = id },
            cancellationToken);

    public Task<IReadOnlyList<QuestionInfo>> GetQuestionInfoAsync(Guid tenantId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        _db.QueryAsync<QuestionInfo>(
            DbScope.ForTenant(tenantId),
            "fn_tests_question_info",
            new { tenantId, ids = ids.ToArray() },
            cancellationToken);

    public async Task<Result> SaveAsync(Guid tenantId, Guid userId, TestWrite test, CancellationToken cancellationToken)
    {
        try
        {
            var saved = await _db.ScalarAsync<bool>(
                DbScope.ForTenant(tenantId),
                SaveRoutine,
                new
                {
                    tenantId,
                    userId,
                    id = test.Id,
                    isNew = test.IsNew,
                    seriesId = test.SeriesId,
                    examCode = test.ExamCode,
                    name = test.Name,
                    kind = test.Kind,
                    durationMinutes = test.DurationMinutes,
                    questionCount = test.QuestionCount,
                    totalMarks = test.TotalMarks,
                    status = test.Status,
                    opensAt = test.OpensAt,
                    closesAt = test.ClosesAt,
                    endAtWindowClose = test.EndAtWindowClose,
                    accessMode = test.AccessMode,
                    languages = test.Languages.ToArray(),
                    timingMode = test.TimingMode,
                    shuffleQuestions = test.ShuffleQuestions,
                    shuffleOptions = test.ShuffleOptions,
                    warnOnTabSwitch = test.WarnOnTabSwitch,
                    tabSwitchLimit = test.TabSwitchLimit,
                    showAnswersAfterTest = test.ShowAnswersAfterTest,
                    allowPause = test.AllowPause,
                    maxAttempts = test.MaxAttempts,
                    resultsPolicy = test.ResultsPolicy,
                    sections = SectionsJson(test.Sections),
                    batchIds = test.BatchIds.ToArray(),
                },
                cancellationToken);

            return saved ? Result.Success() : Errors.TestNotFound;
        }
        catch (PostgresException exception) when (PostgresErrors.IsTestLocked(exception))
        {
            return Errors.TestLocked;
        }
        catch (PostgresException exception) when (PostgresErrors.IsUnknownExam(exception))
        {
            return Errors.ValidationField("exam", "Choose an exam: JEE Main, JEE Advanced, NEET UG, UPSC Prelims, SSC CGL or Bank PO.");
        }
    }

    public async Task<Result> AddQuestionsAsync(
        Guid tenantId,
        Guid userId,
        Guid testId,
        IReadOnlyList<Guid> sectionIds,
        IReadOnlyList<Guid> questionIds,
        string status,
        CancellationToken cancellationToken)
    {
        try
        {
            var saved = await _db.ScalarAsync<bool>(
                DbScope.ForTenant(tenantId),
                "fn_tests_add_questions",
                new { tenantId, userId, testId, sectionIds = sectionIds.ToArray(), questionIds = questionIds.ToArray(), status },
                cancellationToken);

            return saved ? Result.Success() : Errors.TestNotFound;
        }
        catch (PostgresException exception) when (PostgresErrors.IsTestLocked(exception))
        {
            return Errors.TestLocked;
        }
    }

    public Task<TestAccessContext?> GetAccessContextAsync(Guid tenantId, Guid testId, Guid studentId, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<TestAccessContext>(
            DbScope.ForTenant(tenantId),
            "fn_tests_access_context",
            new { tenantId, testId, studentId },
            cancellationToken);

    public Task<IReadOnlyList<TestStatusChange>> SyncStatusAsync(CancellationToken cancellationToken) =>
        _db.QueryAsync<TestStatusChange>(DbScope.Platform, "fn_tests_sync_status", null, cancellationToken);

    private static object ListParameters(Guid tenantId, TestFilter filter, int offset, int limit) => new
    {
        tenantId,
        status = filter.Status,
        seriesId = filter.SeriesId,
        search = filter.Search,
        offset,
        limit,
    };

    private static string SectionsJson(IReadOnlyList<SectionWrite> sections) =>
        JsonSerializer.Serialize(
            sections.Select(section => new
            {
                section.Id,
                section.Name,
                section.SubjectName,
                section.DisplayOrder,
                section.QuestionCount,
                section.DurationMinutes,
                section.MaxAttemptQuestions,
                Rules = section.Rules.Select(rule => new
                {
                    rule.QuestionType,
                    rule.MarksCorrect,
                    rule.MarksNegative,
                    rule.UnattemptedMarks,
                    rule.PartialMarking,
                    rule.PartialMarksPerOption,
                }),
                section.QuestionIds,
            }),
            Json);
}
