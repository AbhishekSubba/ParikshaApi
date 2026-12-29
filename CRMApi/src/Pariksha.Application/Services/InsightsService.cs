using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Results;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Results;

namespace Pariksha.Application.Services;

public sealed class InsightsService : IInsightsService
{
    /// <summary>The home screen lists this many upcoming tests.</summary>
    private const int UpcomingCount = 5;

    private readonly IInsightsRepository _insights;
    private readonly ITestService _tests;
    private readonly ISubjectAccess _subjectAccess;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public InsightsService(
        IInsightsRepository insights,
        ITestService tests,
        ISubjectAccess subjectAccess,
        ICurrentUser currentUser,
        IClock clock)
    {
        _insights = insights;
        _tests = tests;
        _subjectAccess = subjectAccess;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<Result<AdminDashboardDto>> GetDashboardAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var now = _clock.UtcNow;

        // A teacher limited to some subjects sees the reports on those subjects only.
        var allowed = await _subjectAccess.GetAllowedAsync(tenantId, cancellationToken);
        var subjectIds = allowed?.ToArray();

        var dashboardTask = _insights.GetDashboardAsync(tenantId, now, cancellationToken);
        var attentionTask = _insights.GetAttentionAsync(tenantId, now, subjectIds, cancellationToken);
        var perDayTask = _insights.GetAttemptsPerDayAsync(tenantId, ResultLimits.DashboardDays, now, cancellationToken);
        var liveTask = _tests.ListAsync(new TestListQuery { Status = TestStatuses.Live, PageSize = UpcomingCount }, cancellationToken);
        var scheduledTask = _tests.ListAsync(new TestListQuery { Status = TestStatuses.Scheduled, PageSize = UpcomingCount }, cancellationToken);
        await Task.WhenAll(dashboardTask, attentionTask, perDayTask, liveTask, scheduledTask);

        var live = await liveTask;
        var scheduled = await scheduledTask;
        if (live.IsFailure)
        {
            return live.Error;
        }

        if (scheduled.IsFailure)
        {
            return scheduled.Error;
        }

        var row = await dashboardTask;
        var canSeeRevenue = RolePermissions.Has(_currentUser.Role, Permissions.SeeRevenue);

        return new AdminDashboardDto
        {
            ActiveStudents = row.ActiveStudents,
            JoinedThisMonth = row.JoinedThisMonth,
            TestsThisWeek = row.TestsThisWeek,
            LiveNow = row.LiveNow,

            // "Scheduled" on the home screen is this week's tests that are not live yet.
            Scheduled = Math.Max(row.TestsThisWeek - row.LiveNow, 0),
            AttemptRate = row.AttemptRate,
            AttemptRateChange = Math.Round(row.AttemptRate - row.AttemptRatePrev, 2, MidpointRounding.AwayFromZero),
            RevenueThisMonth = canSeeRevenue ? row.RevenueThisMonth : 0,
            NewEnrolments = row.NewEnrolments,
            UpcomingTests = live.Value.Items.Concat(scheduled.Value.Items).Take(UpcomingCount).ToList(),
            Attention = AdminInsightsBuilder.Attention(await attentionTask),
            AttemptsPerDay = (await perDayTask).Select(day => new AttemptsPerDayDto { Date = day.Day, Attempts = day.Attempts }).ToList(),
        };
    }

    public async Task<Result<IReadOnlyList<AdminTestRowDto>>> ListAnalyticsTestsAsync(CancellationToken cancellationToken)
    {
        var ended = await _tests.ListAsync(new TestListQuery { Status = TestStatuses.Ended, Page = 1, PageSize = TestLimits.MaxPageSize }, cancellationToken);
        return ended.IsFailure
            ? ended.Error
            : Result<IReadOnlyList<AdminTestRowDto>>.Success(ended.Value.Items);
    }

    public async Task<Result<TestAnalyticsDto>> GetTestAnalyticsAsync(Guid testId, Guid? batchId, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var summary = await _insights.GetAnalyticsSummaryAsync(tenantId, testId, batchId, cancellationToken);
        switch (summary.Code)
        {
            case "ok":
                break;
            case "not_found":
                return Errors.TestNotFound;
            case "not_finished":
                return Errors.TestNotFinished;
            case "no_batch":
                return Errors.BatchNotFound;
            default:
                throw new InvalidOperationException($"fn_analytics_summary returned an unexpected result: '{summary.Code}'.");
        }

        var range = await _insights.GetScoreRangeAsync(tenantId, testId, batchId, cancellationToken);
        var (width, origin) = AdminInsightsBuilder.Axis(summary.TotalMarks, range.Lowest);

        var distributionTask = _insights.GetDistributionAsync(tenantId, testId, batchId, width, origin, cancellationToken);
        var subjectsTask = _insights.GetSubjectAveragesAsync(tenantId, testId, batchId, cancellationToken);
        var hardestTask = _insights.GetHardestAsync(tenantId, testId, batchId, ResultLimits.HardestQuestions, cancellationToken);
        await Task.WhenAll(distributionTask, subjectsTask, hardestTask);

        return AdminInsightsBuilder.Analytics(
            testId,
            summary,
            AdminInsightsBuilder.Distribution(summary.TotalMarks, range, await distributionTask),
            await subjectsTask,
            await hardestTask);
    }
}
