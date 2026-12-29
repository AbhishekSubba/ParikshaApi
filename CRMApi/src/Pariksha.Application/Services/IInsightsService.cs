using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>The numbers the institute's staff read: the admin home screen and the analytics of a finished test.</summary>
public interface IInsightsService
{
    Task<Result<AdminDashboardDto>> GetDashboardAsync(CancellationToken cancellationToken);

    /// <summary>The tests that have ended, newest first, for the analytics screen's picker.</summary>
    Task<Result<IReadOnlyList<AdminTestRowDto>>> ListAnalyticsTestsAsync(CancellationToken cancellationToken);

    /// <summary>Results of a finished test, for every batch or for one. 404 TEST_NOT_FOUND or BATCH_NOT_FOUND, 409 TEST_NOT_FINISHED.</summary>
    Task<Result<TestAnalyticsDto>> GetTestAnalyticsAsync(Guid testId, Guid? batchId, CancellationToken cancellationToken);
}
