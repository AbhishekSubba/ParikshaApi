using System.Text.Json;
using Npgsql;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Content;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class QuestionRepository : IQuestionRepository
{
    private const string ListRoutine =
        "fn_question_list";

    private const string CreateRoutine =
        "fn_question_create";

    private const string UpdateRoutine =
        "fn_question_update";

    private readonly IDbExecutor _db;

    public QuestionRepository(IDbExecutor db)
    {
        _db = db;
    }

    public async Task<QuestionPageResult> ListAsync(Guid tenantId, QuestionFilter filter, CancellationToken cancellationToken)
    {
        var scope = DbScope.ForTenant(tenantId);
        var rows = await _db.QueryAsync<QuestionSummary>(scope, ListRoutine, ListParameters(tenantId, filter, filter.Offset, filter.Limit), cancellationToken);

        if (rows.Count > 0)
        {
            return new QuestionPageResult(rows, rows[0].TotalCount);
        }

        if (filter.Offset == 0)
        {
            return new QuestionPageResult(rows, 0);
        }

        // A page past the end has no rows, so there is no row to read the total from. Ask for the first row instead.
        var first = await _db.QueryAsync<QuestionSummary>(scope, ListRoutine, ListParameters(tenantId, filter, 0, 1), cancellationToken);
        return new QuestionPageResult(rows, first.Count > 0 ? first[0].TotalCount : 0);
    }

    public async Task<QuestionCounts> GetCountsAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<QuestionCounts>(
            DbScope.ForTenant(tenantId),
            "fn_question_counts",
            new { tenantId },
            cancellationToken) ?? new QuestionCounts();

    public Task<QuestionRecord?> GetAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<QuestionRecord>(
            DbScope.ForTenant(tenantId),
            "fn_question_get",
            new { tenantId, id },
            cancellationToken);

    public Task<QuestionUsage?> GetUsageAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<QuestionUsage>(
            DbScope.ForTenant(tenantId),
            "fn_question_usage",
            new { tenantId, id },
            cancellationToken);

    public async Task<Result> CreateAsync(
        Guid tenantId,
        Guid userId,
        Guid id,
        QuestionWrite question,
        Guid passageId,
        Guid? copiedFromId,
        Guid? supersedesId,
        CancellationToken cancellationToken)
    {
        try
        {
            await _db.ScalarAsync<Guid>(
                DbScope.ForTenant(tenantId),
                CreateRoutine,
                new
                {
                    tenantId,
                    id,
                    userId,
                    family = question.Family,
                    subjectId = question.SubjectId,
                    topicId = question.TopicId,
                    type = question.Type,
                    difficulty = question.Difficulty,
                    stemHtml = question.StemHtml,
                    stemText = question.StemText,
                    stemHash = question.StemHash,
                    solutionHtml = question.SolutionHtml,
                    marks = question.Marks,
                    negative = question.Negative,
                    numericAnswer = question.NumericAnswer,
                    numericTolerance = question.NumericTolerance,
                    figureUrl = question.FigureUrl,
                    figureAlt = question.FigureAlt,
                    figureCaption = question.FigureCaption,
                    status = question.Status,
                    options = OptionsJson(question.Options),
                    passageId,
                    passageTitle = question.Passage?.Title,
                    passageBodyHtml = question.Passage?.BodyHtml,
                    copiedFromId,
                    supersedesId,
                    alternateAnswers = AlternateAnswers.ToJson(question.Alternates ?? []),
                    marksToAll = question.MarksToAll,
                },
                cancellationToken);

            return Result.Success();
        }
        catch (PostgresException exception) when (PostgresErrors.IsQuestionIncomplete(exception))
        {
            return Errors.QuestionIncomplete([QuestionChecklist.Answer]);
        }
        catch (PostgresException exception) when (PostgresErrors.IsForeignKey(exception))
        {
            return Errors.ValidationField("topic", "This subject or topic was just removed. Choose another one.");
        }
    }

    public async Task<Result> UpdateAsync(
        Guid tenantId,
        Guid userId,
        Guid id,
        QuestionWrite question,
        Guid newPassageId,
        CancellationToken cancellationToken)
    {
        try
        {
            var found = await _db.ScalarAsync<bool>(
                DbScope.ForTenant(tenantId),
                UpdateRoutine,
                new
                {
                    tenantId,
                    id,
                    userId,
                    subjectId = question.SubjectId,
                    topicId = question.TopicId,
                    type = question.Type,
                    difficulty = question.Difficulty,
                    stemHtml = question.StemHtml,
                    stemText = question.StemText,
                    stemHash = question.StemHash,
                    solutionHtml = question.SolutionHtml,
                    marks = question.Marks,
                    negative = question.Negative,
                    numericAnswer = question.NumericAnswer,
                    numericTolerance = question.NumericTolerance,
                    figureUrl = question.FigureUrl,
                    figureAlt = question.FigureAlt,
                    figureCaption = question.FigureCaption,
                    status = question.Status,
                    options = OptionsJson(question.Options),
                    newPassageId,
                    passageTitle = question.Passage?.Title,
                    passageBodyHtml = question.Passage?.BodyHtml,
                    family = question.Family,
                    alternateAnswers = AlternateAnswers.ToJson(question.Alternates ?? []),
                    marksToAll = question.MarksToAll,
                },
                cancellationToken);

            return found ? Result.Success() : Errors.QuestionNotFound;
        }
        catch (PostgresException exception) when (PostgresErrors.IsQuestionLocked(exception))
        {
            return Errors.QuestionLocked;
        }
        catch (PostgresException exception) when (PostgresErrors.IsQuestionIncomplete(exception))
        {
            return Errors.QuestionIncomplete([QuestionChecklist.Answer]);
        }
        catch (PostgresException exception) when (PostgresErrors.IsForeignKey(exception))
        {
            return Errors.ValidationField("topic", "This subject or topic was just removed. Choose another one.");
        }
    }

    public Task<int> ArchiveAsync(Guid tenantId, Guid userId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        _db.ScalarAsync<int>(
            DbScope.ForTenant(tenantId),
            "fn_question_archive",
            new { tenantId, userId, ids = ids.ToArray() },
            cancellationToken);

    public Task<int> ChangeTopicAsync(Guid tenantId, Guid userId, IReadOnlyCollection<Guid> ids, string subject, string topic, CancellationToken cancellationToken) =>
        _db.ScalarAsync<int>(
            DbScope.ForTenant(tenantId),
            "fn_question_change_topic",
            new { tenantId, userId, ids = ids.ToArray(), subject, topic },
            cancellationToken);

    public Task<int> DuplicateAsync(Guid tenantId, Guid userId, IReadOnlyList<Guid> ids, IReadOnlyList<Guid> newIds, CancellationToken cancellationToken) =>
        _db.ScalarAsync<int>(
            DbScope.ForTenant(tenantId),
            "fn_question_duplicate",
            new { tenantId, userId, ids = ids.ToArray(), newIds = newIds.ToArray() },
            cancellationToken);

    public Task<bool> IsInCheckedTestAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(DbScope.ForTenant(tenantId), "fn_question_in_checked_test", new { tenantId, id }, cancellationToken);

    public Task<IReadOnlyList<Guid>> GetSubjectIdsAsync(Guid tenantId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        _db.QueryAsync<Guid>(
            DbScope.ForTenant(tenantId),
            "fn_question_subject_ids",
            new { tenantId, ids = ids.ToArray() },
            cancellationToken);

    public async Task<IReadOnlySet<string>> GetExistingStemHashesAsync(Guid tenantId, IReadOnlyCollection<string> hashes, CancellationToken cancellationToken)
    {
        var found = await _db.QueryAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_question_existing_hashes",
            new { tenantId, hashes = hashes.ToArray() },
            cancellationToken);

        return found.ToHashSet(StringComparer.Ordinal);
    }

    private static object ListParameters(Guid tenantId, QuestionFilter filter, int offset, int limit) =>
        new
        {
            tenantId,
            family = filter.Family,
            subject = filter.Subject,
            topic = filter.Topic,
            type = filter.Type,
            difficulty = filter.Difficulty,
            status = filter.Status,
            search = filter.Search,
            offset,
            limit,
        };

    /// <summary>The options as the json array the routines read: {key, html, correct, ord}.</summary>
    internal static string OptionsJson(IEnumerable<OptionWrite> options) =>
        JsonSerializer.Serialize(options.Select(option => new { key = option.Key, html = option.Html, correct = option.Correct, ord = option.Order }));
}
