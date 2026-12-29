using System.Text.Json;
using Pariksha.Application.Abstractions;
using Pariksha.Domain.Attempts;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class AttemptRepository : IAttemptRepository
{
    // fn_attempts_write_answers reads these camelCase keys.
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly IDbExecutor _db;

    public AttemptRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<AttemptBriefRecord?> GetBriefAsync(Guid tenantId, Guid testId, Guid studentId, DateTimeOffset now, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<AttemptBriefRecord>(
            DbScope.ForTenant(tenantId),
            "fn_attempts_brief",
            new { tenantId, testId, studentId, now },
            cancellationToken);

    public Task<IReadOnlyList<BriefSectionRecord>> GetBriefSectionsAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken) =>
        _db.QueryAsync<BriefSectionRecord>(
            DbScope.ForTenant(tenantId),
            "fn_attempts_brief_sections",
            new { tenantId, testId },
            cancellationToken);

    public Task<IReadOnlyList<MarkingRecord>> GetMarkingAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken) =>
        _db.QueryAsync<MarkingRecord>(
            DbScope.ForTenant(tenantId),
            "fn_attempts_marking",
            new { tenantId, testId },
            cancellationToken);

    public async Task<StartRow> StartAsync(Guid tenantId, Guid testId, Guid studentId, string language, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var row = await _db.QueryFirstOrDefaultAsync<StartRow>(
            DbScope.ForTenant(tenantId),
            "fn_attempts_start",
            new { tenantId, testId, studentId, language, now },
            cancellationToken);

        return row ?? throw new InvalidOperationException("fn_attempts_start returned no row.");
    }

    public Task<AttemptRecord?> GetAsync(Guid tenantId, Guid attemptId, Guid? studentId, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<AttemptRecord>(
            DbScope.ForTenant(tenantId),
            "fn_attempts_get",
            new { tenantId, attemptId, studentId },
            cancellationToken);

    public Task<IReadOnlyList<PaperRow>> GetPaperAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken) =>
        _db.QueryAsync<PaperRow>(
            DbScope.ForTenant(tenantId),
            "fn_attempts_paper",
            new { tenantId, testId },
            cancellationToken);

    public Task<IReadOnlyList<SavedAnswerRecord>> GetAnswersAsync(Guid tenantId, Guid attemptId, CancellationToken cancellationToken) =>
        _db.QueryAsync<SavedAnswerRecord>(
            DbScope.ForTenant(tenantId),
            "fn_attempts_answers",
            new { tenantId, attemptId },
            cancellationToken);

    public async Task<SaveRow> SaveAnswersAsync(
        Guid tenantId,
        Guid attemptId,
        Guid studentId,
        IReadOnlyList<AnswerWrite> answers,
        int tabSwitchCount,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var row = await _db.QueryFirstOrDefaultAsync<SaveRow>(
            DbScope.ForTenant(tenantId),
            "fn_attempts_save_answers",
            new { tenantId, attemptId, studentId, answers = AnswersJson(answers), tabSwitchCount, now },
            cancellationToken);

        return row ?? throw new InvalidOperationException("fn_attempts_save_answers returned no row.");
    }

    public async Task<SubmitRow> SubmitAsync(
        Guid tenantId,
        Guid attemptId,
        Guid? studentId,
        IReadOnlyList<AnswerWrite> answers,
        int tabSwitchCount,
        string reason,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var row = await _db.QueryFirstOrDefaultAsync<SubmitRow>(
            DbScope.ForTenant(tenantId),
            "fn_attempts_submit",
            new { tenantId, attemptId, studentId, answers = AnswersJson(answers), tabSwitchCount, reason, now },
            cancellationToken);

        return row ?? throw new InvalidOperationException("fn_attempts_submit returned no row.");
    }

    public Task<IReadOnlyList<ExpiredAttemptRecord>> GetExpiredAsync(DateTimeOffset now, int limit, CancellationToken cancellationToken) =>
        _db.QueryAsync<ExpiredAttemptRecord>(
            DbScope.Platform,
            "fn_attempts_expired",
            new { now, limit },
            cancellationToken);

    internal static string AnswersJson(IReadOnlyList<AnswerWrite> answers) =>
        JsonSerializer.Serialize(
            answers.Select(answer => new
            {
                questionId = answer.QuestionId,
                selectedKeys = answer.SelectedKeys,
                numericText = answer.NumericText,
                status = answer.Status,
                timeSpentSeconds = answer.TimeSpentSeconds,
                seq = answer.Seq,
            }),
            Json);
}
