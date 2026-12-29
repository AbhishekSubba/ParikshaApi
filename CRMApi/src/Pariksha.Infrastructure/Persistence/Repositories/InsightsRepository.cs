using Pariksha.Application.Abstractions;
using Pariksha.Domain.Results;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class InsightsRepository : IInsightsRepository
{
    private readonly IDbExecutor _db;

    public InsightsRepository(IDbExecutor db)
    {
        _db = db;
    }

    public async Task<DashboardRow> GetDashboardAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var row = await _db.QueryFirstOrDefaultAsync<DashboardRow>(
            DbScope.ForTenant(tenantId),
            "fn_admin_dashboard",
            new { tenantId, now },
            cancellationToken);

        return row ?? throw new InvalidOperationException("fn_admin_dashboard returned no row.");
    }

    public async Task<AttentionRow> GetAttentionAsync(Guid tenantId, DateTimeOffset now, IReadOnlyCollection<Guid>? subjectIds, CancellationToken cancellationToken)
    {
        var row = await _db.QueryFirstOrDefaultAsync<AttentionRow>(
            DbScope.ForTenant(tenantId),
            "fn_admin_attention",
            new { tenantId, now, subjectIds = subjectIds?.ToArray() },
            cancellationToken);

        return row ?? throw new InvalidOperationException("fn_admin_attention returned no row.");
    }

    public Task<IReadOnlyList<AttemptsPerDayRow>> GetAttemptsPerDayAsync(Guid tenantId, int days, DateTimeOffset now, CancellationToken cancellationToken) =>
        _db.QueryAsync<AttemptsPerDayRow>(
            DbScope.ForTenant(tenantId),
            "fn_admin_attempts_per_day",
            new { tenantId, days, now },
            cancellationToken);

    public async Task<AnalyticsSummaryRow> GetAnalyticsSummaryAsync(Guid tenantId, Guid testId, Guid? batchId, CancellationToken cancellationToken)
    {
        var row = await _db.QueryFirstOrDefaultAsync<AnalyticsSummaryRow>(
            DbScope.ForTenant(tenantId),
            "fn_analytics_summary",
            new { tenantId, testId, batchId },
            cancellationToken);

        return row ?? throw new InvalidOperationException("fn_analytics_summary returned no row.");
    }

    public async Task<ScoreRangeRow> GetScoreRangeAsync(Guid tenantId, Guid testId, Guid? batchId, CancellationToken cancellationToken)
    {
        var row = await _db.QueryFirstOrDefaultAsync<ScoreRangeRow>(
            DbScope.ForTenant(tenantId),
            "fn_analytics_score_range",
            new { tenantId, testId, batchId },
            cancellationToken);

        return row ?? throw new InvalidOperationException("fn_analytics_score_range returned no row.");
    }

    public Task<IReadOnlyList<DistributionRow>> GetDistributionAsync(Guid tenantId, Guid testId, Guid? batchId, decimal width, decimal origin, CancellationToken cancellationToken) =>
        _db.QueryAsync<DistributionRow>(
            DbScope.ForTenant(tenantId),
            "fn_analytics_distribution",
            new { tenantId, testId, batchId, width, origin },
            cancellationToken);

    public Task<IReadOnlyList<SubjectAverageRow>> GetSubjectAveragesAsync(Guid tenantId, Guid testId, Guid? batchId, CancellationToken cancellationToken) =>
        _db.QueryAsync<SubjectAverageRow>(
            DbScope.ForTenant(tenantId),
            "fn_analytics_sections",
            new { tenantId, testId, batchId },
            cancellationToken);

    public Task<IReadOnlyList<HardQuestionRow>> GetHardestAsync(Guid tenantId, Guid testId, Guid? batchId, int limit, CancellationToken cancellationToken) =>
        _db.QueryAsync<HardQuestionRow>(
            DbScope.ForTenant(tenantId),
            "fn_analytics_hardest",
            new { tenantId, testId, batchId, limit },
            cancellationToken);
}
