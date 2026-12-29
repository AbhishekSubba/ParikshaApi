using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Results;
using static Pariksha.Application.Tests.AssessmentTestData;

namespace Pariksha.Application.Tests;

public sealed class InsightsServiceTests
{
    private readonly IInsightsRepository _insights = Substitute.For<IInsightsRepository>();
    private readonly ITestService _tests = Substitute.For<ITestService>();
    private readonly ISubjectAccess _subjectAccess = Substitute.For<ISubjectAccess>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FakeClock _clock = new();
    private readonly InsightsService _service;

    public InsightsServiceTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.TenantId.Returns(TestData.TenantId);
        _currentUser.UserId.Returns(TestData.AdminId);
        _currentUser.Role.Returns(Roles.InstituteAdmin);
        _subjectAccess.GetAllowedAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlySet<Guid>?>(null));

        _insights.GetDashboardAsync(TestData.TenantId, Now, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new DashboardRow
            {
                ActiveStudents = 1200,
                JoinedThisMonth = 80,
                TestsThisWeek = 5,
                LiveNow = 2,
                AttemptRate = 78.5m,
                AttemptRatePrev = 74m,
                RevenueThisMonth = 125000m,
                NewEnrolments = 31,
            }));
        _insights.GetAttentionAsync(TestData.TenantId, Now, Arg.Any<IReadOnlyCollection<Guid>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AttentionRow()));
        _insights.GetAttemptsPerDayAsync(TestData.TenantId, ResultLimits.DashboardDays, Now, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<AttemptsPerDayRow>>([new AttemptsPerDayRow { Day = new DateOnly(2026, 12, 4), Attempts = 310 }]));

        _tests.ListAsync(Arg.Any<TestListQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<PagedResult<AdminTestRowDto>>>(new PagedResult<AdminTestRowDto>([new AdminTestRowDto { Id = TestId, Name = "Full Test 07" }], 1, 1, 5)));

        _service = new InsightsService(_insights, _tests, _subjectAccess, _currentUser, _clock);
    }

    [Fact]
    public async Task The_home_screen_numbers_come_from_the_database_and_the_change_is_in_points()
    {
        var result = await _service.GetDashboardAsync(CancellationToken.None);

        var dashboard = result.Value;
        Assert.Equal(1200, dashboard.ActiveStudents);
        Assert.Equal(2, dashboard.LiveNow);
        Assert.Equal(3, dashboard.Scheduled);               // 5 this week, 2 of them live
        Assert.Equal(4.5m, dashboard.AttemptRateChange);
        Assert.Equal(125000m, dashboard.RevenueThisMonth);
        Assert.Equal(310, Assert.Single(dashboard.AttemptsPerDay).Attempts);
    }

    [Fact]
    public async Task Scheduled_is_never_below_zero()
    {
        _insights.GetDashboardAsync(TestData.TenantId, Now, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new DashboardRow { TestsThisWeek = 1, LiveNow = 3 }));

        var result = await _service.GetDashboardAsync(CancellationToken.None);

        Assert.Equal(0, result.Value.Scheduled);
    }

    [Theory]
    [InlineData(Roles.Teacher)]
    [InlineData(Roles.Counsellor)]
    public async Task A_role_that_may_not_see_revenue_gets_zero(string role)
    {
        _currentUser.Role.Returns(role);

        var result = await _service.GetDashboardAsync(CancellationToken.None);

        Assert.Equal(0m, result.Value.RevenueThisMonth);
        Assert.Equal(1200, result.Value.ActiveStudents);
    }

    [Fact]
    public async Task The_next_tests_are_the_live_ones_then_the_scheduled_ones_and_never_more_than_five()
    {
        var live = Enumerable.Range(1, 4).Select(n => new AdminTestRowDto { Id = Guid.NewGuid(), Name = $"Live {n}" }).ToList();
        var scheduled = Enumerable.Range(1, 4).Select(n => new AdminTestRowDto { Id = Guid.NewGuid(), Name = $"Next {n}" }).ToList();
        _tests.ListAsync(Arg.Is<TestListQuery>(query => query.Status == "live"), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<PagedResult<AdminTestRowDto>>>(new PagedResult<AdminTestRowDto>(live, 4, 1, 5)));
        _tests.ListAsync(Arg.Is<TestListQuery>(query => query.Status == "scheduled"), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<PagedResult<AdminTestRowDto>>>(new PagedResult<AdminTestRowDto>(scheduled, 4, 1, 5)));

        var result = await _service.GetDashboardAsync(CancellationToken.None);

        Assert.Equal(new[] { "Live 1", "Live 2", "Live 3", "Live 4", "Next 1" }, result.Value.UpcomingTests.Select(test => test.Name).ToArray());
    }

    [Fact]
    public async Task A_teacher_limited_to_some_subjects_sees_the_reports_on_those_subjects_only()
    {
        var physics = Guid.Parse("00000000-0000-7000-8000-000000000ccc");
        _subjectAccess.GetAllowedAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>?>(new HashSet<Guid> { physics }));

        await _service.GetDashboardAsync(CancellationToken.None);

        await _insights.Received(1).GetAttentionAsync(
            TestData.TenantId, Now, Arg.Is<IReadOnlyCollection<Guid>?>(ids => ids != null && ids.SequenceEqual(new[] { physics })), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_failure_to_list_the_tests_is_passed_on()
    {
        _tests.ListAsync(Arg.Any<TestListQuery>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<PagedResult<AdminTestRowDto>>>(Errors.Forbidden));

        var result = await _service.GetDashboardAsync(CancellationToken.None);

        Assert.Equal(Errors.Forbidden.Code, result.Error.Code);
    }

    // ------------------------------------------------------------------ Analytics

    [Theory]
    [InlineData("not_found", "TEST_NOT_FOUND")]
    [InlineData("not_finished", "TEST_NOT_FINISHED")]
    [InlineData("no_batch", "BATCH_NOT_FOUND")]
    public async Task A_test_that_cannot_be_analysed_is_reported_with_its_own_code(string code, string expected)
    {
        _insights.GetAnalyticsSummaryAsync(TestData.TenantId, TestId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AnalyticsSummaryRow { Code = code }));

        var result = await _service.GetTestAnalyticsAsync(TestId, null, CancellationToken.None);

        Assert.Equal(expected, result.Error.Code);
        await _insights.DidNotReceiveWithAnyArgs().GetScoreRangeAsync(default, default, default, default);
    }

    [Fact]
    public async Task A_finished_test_is_analysed_with_bands_made_from_its_marks()
    {
        _insights.GetAnalyticsSummaryAsync(TestData.TenantId, TestId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new AnalyticsSummaryRow
            {
                Code = "ok",
                TestName = "Full Test 07",
                HeldOn = new DateOnly(2026, 12, 1),
                Registered = 500,
                Attempted = 420,
                TotalMarks = 300,
                AverageScore = 141.2m,
                MedianScore = 138m,
                HighestScore = 287m,
                DurationMinutes = 180,
            }));
        _insights.GetScoreRangeAsync(TestData.TenantId, TestId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ScoreRangeRow { Lowest = 12, Highest = 287 }));
        _insights.GetDistributionAsync(TestData.TenantId, TestId, Arg.Any<Guid?>(), Arg.Any<decimal>(), Arg.Any<decimal>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<DistributionRow>>([new DistributionRow { Bucket = 4, Students = 90 }]));
        _insights.GetSubjectAveragesAsync(TestData.TenantId, TestId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<SubjectAverageRow>>([new SubjectAverageRow { Name = "Physics", Average = 40, MaxScore = 100 }]));
        _insights.GetHardestAsync(TestData.TenantId, TestId, Arg.Any<Guid?>(), ResultLimits.HardestQuestions, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<HardQuestionRow>>([]));

        var result = await _service.GetTestAnalyticsAsync(TestId, null, CancellationToken.None);

        var analytics = result.Value;
        Assert.Equal(10, analytics.Distribution.Count);
        Assert.Equal(90, analytics.Distribution[4].Count);
        Assert.Equal(420, analytics.Attempted);
        Assert.Equal("Physics", Assert.Single(analytics.SubjectAverages).Name);

        // 300 marks make bands 30 wide, from zero.
        await _insights.Received(1).GetDistributionAsync(TestData.TenantId, TestId, Arg.Any<Guid?>(), 30m, Arg.Is<decimal>(origin => origin == 0m), Arg.Any<CancellationToken>());
    }
}
