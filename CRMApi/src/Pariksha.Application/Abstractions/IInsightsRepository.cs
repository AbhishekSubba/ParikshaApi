using Pariksha.Domain.Results;

namespace Pariksha.Application.Abstractions;

/// <summary>What the admin home and the analytics screen read.</summary>
public interface IInsightsRepository
{
    Task<DashboardRow> GetDashboardAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<AttentionRow> GetAttentionAsync(Guid tenantId, DateTimeOffset now, IReadOnlyCollection<Guid>? subjectIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<AttemptsPerDayRow>> GetAttemptsPerDayAsync(Guid tenantId, int days, DateTimeOffset now, CancellationToken cancellationToken);

    Task<AnalyticsSummaryRow> GetAnalyticsSummaryAsync(Guid tenantId, Guid testId, Guid? batchId, CancellationToken cancellationToken);

    Task<ScoreRangeRow> GetScoreRangeAsync(Guid tenantId, Guid testId, Guid? batchId, CancellationToken cancellationToken);

    Task<IReadOnlyList<DistributionRow>> GetDistributionAsync(Guid tenantId, Guid testId, Guid? batchId, decimal width, decimal origin, CancellationToken cancellationToken);

    Task<IReadOnlyList<SubjectAverageRow>> GetSubjectAveragesAsync(Guid tenantId, Guid testId, Guid? batchId, CancellationToken cancellationToken);

    Task<IReadOnlyList<HardQuestionRow>> GetHardestAsync(Guid tenantId, Guid testId, Guid? batchId, int limit, CancellationToken cancellationToken);
}
