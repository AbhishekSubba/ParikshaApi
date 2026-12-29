using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Services;
using Pariksha.Domain.Attempts;
using static Pariksha.Application.Tests.AssessmentTestData;
using static Pariksha.Application.Tests.AttemptTestData;

namespace Pariksha.Application.Tests;

public sealed class AttemptAutoSubmitterTests
{
    private readonly IAttemptRepository _attempts = Substitute.For<IAttemptRepository>();
    private readonly IAttemptSubmittedHandler _handler = Substitute.For<IAttemptSubmittedHandler>();
    private readonly FakeClock _clock = new();
    private readonly AttemptAutoSubmitter _submitter;

    public AttemptAutoSubmitterTests()
    {
        _handler.HandleAsync(Arg.Any<AttemptSubmitted>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        _submitter = new AttemptAutoSubmitter(
            _attempts,
            _clock,
            new AttemptSubmissionNotifier([_handler], NullLogger<AttemptSubmissionNotifier>.Instance),
            NullLogger<AttemptAutoSubmitter>.Instance);
    }

    private void TheAttemptIs(AttemptRecord? attempt) =>
        _attempts.GetAsync(TestData.TenantId, AttemptId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(attempt));

    private void SubmitGives(SubmitRow row) =>
        _attempts.SubmitAsync(
                TestData.TenantId, AttemptId, Arg.Any<Guid?>(), Arg.Any<IReadOnlyList<AnswerWrite>>(), Arg.Any<int>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(row));

    private static SubmitRow Submitted(bool newly = true) =>
        new() { Code = "ok", SubmittedAt = Now, NewlySubmitted = newly, TestId = TestId, StudentId = StudentId };

    [Fact]
    public async Task An_attempt_past_its_deadline_is_submitted_as_a_timeout_by_the_system_and_the_handlers_hear_of_it()
    {
        TheAttemptIs(Attempt(deadline: Now.AddSeconds(-10)));
        SubmitGives(Submitted());

        var submitted = await _submitter.SubmitExpiredAsync(TestData.TenantId, AttemptId, CancellationToken.None);

        Assert.True(submitted);
        await _attempts.Received(1).SubmitAsync(
            TestData.TenantId, AttemptId, Arg.Is<Guid?>(student => student == null), Arg.Is<IReadOnlyList<AnswerWrite>>(answers => answers.Count == 0), Arg.Any<int>(), SubmitReasons.Timeout, Now, Arg.Any<CancellationToken>());
        await _handler.Received(1).HandleAsync(
            Arg.Is<AttemptSubmitted>(e => e.AttemptId == AttemptId && e.TestId == TestId && e.StudentId == StudentId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task An_attempt_that_still_has_time_is_left_alone()
    {
        TheAttemptIs(Attempt(deadline: Now.AddMinutes(5)));

        var submitted = await _submitter.SubmitExpiredAsync(TestData.TenantId, AttemptId, CancellationToken.None);

        Assert.False(submitted);
        await _attempts.DidNotReceiveWithAnyArgs().SubmitAsync(default, default, default, default!, default, default!, default, default);
    }

    [Fact]
    public async Task An_attempt_already_submitted_or_missing_is_left_alone()
    {
        TheAttemptIs(Attempt(status: AttemptStatuses.Submitted, deadline: Now.AddMinutes(-5)));
        Assert.False(await _submitter.SubmitExpiredAsync(TestData.TenantId, AttemptId, CancellationToken.None));

        TheAttemptIs(null);
        Assert.False(await _submitter.SubmitExpiredAsync(TestData.TenantId, AttemptId, CancellationToken.None));

        await _attempts.DidNotReceiveWithAnyArgs().SubmitAsync(default, default, default, default!, default, default!, default, default);
        await _handler.DidNotReceiveWithAnyArgs().HandleAsync(default!, default);
    }

    [Fact]
    public async Task When_the_student_submits_in_the_same_instant_the_handlers_are_not_told_twice()
    {
        TheAttemptIs(Attempt(deadline: Now.AddSeconds(-10)));
        SubmitGives(Submitted(newly: false));

        var submitted = await _submitter.SubmitExpiredAsync(TestData.TenantId, AttemptId, CancellationToken.None);

        Assert.False(submitted);
        await _handler.DidNotReceiveWithAnyArgs().HandleAsync(default!, default);
    }

    [Fact]
    public async Task The_sweep_submits_every_expired_attempt_and_goes_on_after_one_fails()
    {
        var broken = Guid.NewGuid();
        var fine = Guid.NewGuid();
        _attempts.GetExpiredAsync(Now, AttemptAutoSubmitter.SweepBatchSize, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ExpiredAttemptRecord>>(
            [
                new ExpiredAttemptRecord { AttemptId = broken, TenantId = TestData.TenantId },
                new ExpiredAttemptRecord { AttemptId = fine, TenantId = TestData.TenantId },
            ]));
        _attempts.GetAsync(TestData.TenantId, broken, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns<Task<AttemptRecord?>>(_ => throw new InvalidOperationException("the database blinked"));
        _attempts.GetAsync(TestData.TenantId, fine, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AttemptRecord?>(Attempt(deadline: Now.AddMinutes(-3))));
        _attempts.SubmitAsync(
                TestData.TenantId, fine, Arg.Any<Guid?>(), Arg.Any<IReadOnlyList<AnswerWrite>>(), Arg.Any<int>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Submitted()));

        var count = await _submitter.SweepAsync(CancellationToken.None);

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task A_sweep_with_nothing_to_do_submits_nothing()
    {
        _attempts.GetExpiredAsync(Now, AttemptAutoSubmitter.SweepBatchSize, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ExpiredAttemptRecord>>([]));

        Assert.Equal(0, await _submitter.SweepAsync(CancellationToken.None));
    }
}

public sealed class AttemptSubmissionNotifierTests
{
    private static AttemptSubmitted Event() => new(TestData.TenantId, AttemptId, TestId, StudentId, Now);

    [Fact]
    public async Task Every_handler_hears_of_the_submit()
    {
        var first = Substitute.For<IAttemptSubmittedHandler>();
        var second = Substitute.For<IAttemptSubmittedHandler>();
        first.HandleAsync(Arg.Any<AttemptSubmitted>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        second.HandleAsync(Arg.Any<AttemptSubmitted>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        var notifier = new AttemptSubmissionNotifier([first, second], NullLogger<AttemptSubmissionNotifier>.Instance);

        await notifier.PublishAsync(Event());

        await first.Received(1).HandleAsync(Event(), Arg.Any<CancellationToken>());
        await second.Received(1).HandleAsync(Event(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_handler_that_throws_does_not_stop_the_next_one_or_the_caller()
    {
        var broken = Substitute.For<IAttemptSubmittedHandler>();
        var fine = Substitute.For<IAttemptSubmittedHandler>();
        broken.HandleAsync(Arg.Any<AttemptSubmitted>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new InvalidOperationException("boom"));
        fine.HandleAsync(Arg.Any<AttemptSubmitted>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        var notifier = new AttemptSubmissionNotifier([broken, fine], NullLogger<AttemptSubmissionNotifier>.Instance);

        await notifier.PublishAsync(Event());

        await fine.Received(1).HandleAsync(Event(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task With_no_handlers_nothing_happens()
    {
        var notifier = new AttemptSubmissionNotifier([], NullLogger<AttemptSubmissionNotifier>.Instance);

        await notifier.PublishAsync(Event());
    }
}
