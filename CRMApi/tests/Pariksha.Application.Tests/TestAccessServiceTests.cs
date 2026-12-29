using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Services;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Identity;
using static Pariksha.Application.Tests.AssessmentTestData;

namespace Pariksha.Application.Tests;

public sealed class TestAccessServiceTests
{
    private readonly ITestRepository _tests = Substitute.For<ITestRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FakeClock _clock = new();
    private readonly TestAccessService _service;

    public TestAccessServiceTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.UserId.Returns(StudentId);
        _currentUser.TenantId.Returns(TestData.TenantId);
        _currentUser.Role.Returns(Roles.Student);

        _service = new TestAccessService(_tests, _currentUser, _clock);
    }

    private void TheTestIs(TestAccessContext? context) =>
        _tests.GetAccessContextAsync(TestData.TenantId, TestId, StudentId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TestAccessContext?>(context));

    [Fact]
    public async Task A_student_may_start_a_free_test_that_is_open()
    {
        TheTestIs(AccessContext(isFree: true));

        var result = await _service.GetForCurrentStudentAsync(TestId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.CanStart);
        Assert.Equal("ok", result.Value.Reason);
        Assert.Equal(Entitlements.Free, result.Value.Entitlement);
        Assert.Equal(180, result.Value.DurationMinutes);
        Assert.Equal(2, result.Value.MaxAttempts);
        Assert.Null(result.Value.SeriesId);
    }

    [Fact]
    public async Task A_student_with_the_series_may_start_until_the_subscription_ends()
    {
        TheTestIs(AccessContext(subscriptionUntil: Now.AddDays(30)));

        var result = await _service.GetForCurrentStudentAsync(TestId, CancellationToken.None);

        Assert.True(result.Value.CanStart);
        Assert.Equal(Entitlements.Subscription, result.Value.Entitlement);
    }

    [Fact]
    public async Task A_subscription_that_has_ended_does_not_let_a_student_in_and_names_the_series_to_buy()
    {
        TheTestIs(AccessContext(subscriptionUntil: Now.AddMinutes(-1)));

        var result = await _service.GetForCurrentStudentAsync(TestId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.CanStart);
        Assert.Equal("not_entitled", result.Value.Reason);
        Assert.Null(result.Value.Entitlement);
        Assert.Equal(SeriesId, result.Value.SeriesId);
    }

    [Fact]
    public async Task A_student_in_a_batch_that_has_the_series_may_start()
    {
        TheTestIs(AccessContext(inBatch: true));

        var result = await _service.GetForCurrentStudentAsync(TestId, CancellationToken.None);

        Assert.True(result.Value.CanStart);
        Assert.Equal(Entitlements.Batch, result.Value.Entitlement);
    }

    [Fact]
    public async Task A_test_open_to_batches_does_not_take_a_buyer_who_is_not_in_one()
    {
        TheTestIs(AccessContext(accessMode: AccessModes.Batches, subscriptionUntil: Now.AddDays(30)));

        var result = await _service.GetForCurrentStudentAsync(TestId, CancellationToken.None);

        Assert.False(result.Value.CanStart);
        Assert.Equal("not_entitled", result.Value.Reason);
    }

    [Fact]
    public async Task A_test_that_has_not_opened_says_when_it_opens()
    {
        TheTestIs(AccessContext(status: TestStatuses.Scheduled, opensAt: Now.AddDays(2), closesAt: Now.AddDays(2).AddHours(3), isFree: true));

        var result = await _service.GetForCurrentStudentAsync(TestId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.CanStart);
        Assert.Equal("not_open_yet", result.Value.Reason);
        Assert.Equal(Now.AddDays(2), result.Value.OpensAt);
    }

    [Fact]
    public async Task A_test_whose_window_has_closed_cannot_be_started()
    {
        TheTestIs(AccessContext(status: TestStatuses.Closed, opensAt: Now.AddDays(-3), closesAt: Now.AddDays(-2), isFree: true));

        var result = await _service.GetForCurrentStudentAsync(TestId, CancellationToken.None);

        Assert.False(result.Value.CanStart);
        Assert.Equal("closed", result.Value.Reason);
    }

    [Fact]
    public async Task A_window_that_ended_a_moment_ago_is_closed_even_if_the_status_was_not_updated_yet()
    {
        TheTestIs(AccessContext(status: TestStatuses.Live, closesAt: Now.AddSeconds(-1), isFree: true));

        var result = await _service.GetForCurrentStudentAsync(TestId, CancellationToken.None);

        Assert.Equal("closed", result.Value.Reason);
    }

    [Fact]
    public async Task A_draft_is_not_found_for_a_student()
    {
        TheTestIs(AccessContext(status: TestStatuses.Draft, isFree: true));

        var result = await _service.GetForCurrentStudentAsync(TestId, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("TEST_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task An_unknown_test_is_not_found()
    {
        TheTestIs(null);

        var result = await _service.GetForCurrentStudentAsync(TestId, CancellationToken.None);

        Assert.Equal("TEST_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task Someone_without_an_institute_or_an_id_gets_no_answer()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _service.GetForCurrentStudentAsync(TestId, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(Errors.TenantRequired.Code, result.Error.Code);
    }

    [Fact]
    public async Task The_check_can_be_asked_for_any_student_by_the_attempt_module()
    {
        var other = Guid.CreateVersion7();
        _tests.GetAccessContextAsync(TestData.TenantId, TestId, other, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TestAccessContext?>(AccessContext(isFree: true)));

        var evaluation = await _service.EvaluateAsync(TestData.TenantId, TestId, other, CancellationToken.None);

        Assert.NotNull(evaluation.Context);
        Assert.True(evaluation.Decision.Allowed);
        Assert.Equal(Entitlements.Free, evaluation.Decision.Entitlement);
    }

    [Theory]
    [InlineData(AccessDenial.None, "ok")]
    [InlineData(AccessDenial.NotFound, "not_found")]
    [InlineData(AccessDenial.NotOpenYet, "not_open_yet")]
    [InlineData(AccessDenial.WindowClosed, "closed")]
    [InlineData(AccessDenial.NotEntitled, "not_entitled")]
    public void Every_reason_has_the_word_the_client_expects(AccessDenial denial, string reason)
    {
        Assert.Equal(reason, TestAccessService.ReasonFor(denial));
    }
}
