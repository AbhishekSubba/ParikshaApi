using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Services;
using Pariksha.Domain.Attempts;
using Pariksha.Domain.Results;
using static Pariksha.Application.Tests.AssessmentTestData;
using static Pariksha.Application.Tests.AttemptTestData;
using static Pariksha.Application.Tests.ResultsTestData;

namespace Pariksha.Application.Tests;

public sealed class ScoringServiceTests
{
    private readonly IAttemptRepository _attempts = Substitute.For<IAttemptRepository>();
    private readonly IResultRepository _results = Substitute.For<IResultRepository>();
    private readonly IResultsCache _cache = Substitute.For<IResultsCache>();
    private readonly IResultsNotifier _notifier = Substitute.For<IResultsNotifier>();
    private readonly FakeClock _clock = new();
    private readonly ScoringService _service;

    public ScoringServiceTests()
    {
        _cache.BumpVersionAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _notifier.LeaderboardChangedAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        _results.GetKeyAsync(TestData.TenantId, TestId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Key()));
        _attempts.GetAnswersAsync(TestData.TenantId, AttemptId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<SavedAnswerRecord>>(
            [
                new SavedAnswerRecord { QuestionId = QuestionOne, SelectedKeys = ["B"], Status = "answered", TimeSpentSeconds = 20 },
                new SavedAnswerRecord { QuestionId = QuestionTwo, SelectedKeys = ["A"], Status = "answered", TimeSpentSeconds = 10 },
            ]));

        SaveGives(new SaveResultRow { Code = "ok", IsRanked = true, TestId = TestId, StudentId = StudentId });

        _service = new ScoringService(_attempts, _results, _cache, _notifier, _clock, NullLogger<ScoringService>.Instance);
    }

    private void TheAttemptIs(AttemptRecord? attempt) =>
        _attempts.GetAsync(TestData.TenantId, AttemptId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(attempt));

    private void SaveGives(SaveResultRow row) =>
        _results.SaveAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<ScoreCard>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(row));

    [Fact]
    public async Task A_submitted_attempt_is_marked_against_the_key_and_saved()
    {
        TheAttemptIs(Attempt(AttemptStatuses.Submitted));

        var result = await _service.ScoreAttemptAsync(TestData.TenantId, AttemptId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(TestId, result.Value.TestId);
        Assert.Equal(StudentId, result.Value.StudentId);
        Assert.True(result.Value.IsRanked);

        // +4 for the right answer, -1 for the wrong one.
        await _results.Received(1).SaveAsync(
            TestData.TenantId,
            AttemptId,
            Arg.Is<ScoreCard>(card => card.Score == 3m && card.Correct == 1 && card.Wrong == 1 && card.MaxScore == 8m),
            Now,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Scoring_makes_the_cached_leaderboards_of_the_test_stale_and_tells_the_readers()
    {
        TheAttemptIs(Attempt(AttemptStatuses.Submitted));

        await _service.ScoreAttemptAsync(TestData.TenantId, AttemptId, CancellationToken.None);

        await _cache.Received(1).BumpVersionAsync(TestData.TenantId, TestId, Arg.Any<CancellationToken>());
        await _notifier.Received(1).LeaderboardChangedAsync(TestData.TenantId, TestId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_cache_that_is_down_does_not_fail_the_scoring()
    {
        TheAttemptIs(Attempt(AttemptStatuses.Submitted));
        _cache.BumpVersionAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Throws(new InvalidOperationException("redis is down"));

        var result = await _service.ScoreAttemptAsync(TestData.TenantId, AttemptId, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task An_unknown_attempt_is_not_found_and_nothing_is_saved()
    {
        TheAttemptIs(null);

        var result = await _service.ScoreAttemptAsync(TestData.TenantId, AttemptId, CancellationToken.None);

        Assert.Equal(Errors.AttemptNotFound.Code, result.Error.Code);
        await _results.DidNotReceiveWithAnyArgs().SaveAsync(default, default, default!, default, default);
    }

    [Fact]
    public async Task An_attempt_still_in_progress_is_not_scored()
    {
        TheAttemptIs(Attempt(AttemptStatuses.InProgress));

        var result = await _service.ScoreAttemptAsync(TestData.TenantId, AttemptId, CancellationToken.None);

        Assert.Equal(Errors.NotSubmitted.Code, result.Error.Code);
        await _results.DidNotReceiveWithAnyArgs().SaveAsync(default, default, default!, default, default);
        await _notifier.DidNotReceiveWithAnyArgs().LeaderboardChangedAsync(default, default, default);
    }

    [Fact]
    public async Task The_database_saying_the_attempt_is_gone_is_reported_as_not_found()
    {
        TheAttemptIs(Attempt(AttemptStatuses.Submitted));
        SaveGives(new SaveResultRow { Code = "not_found" });

        var result = await _service.ScoreAttemptAsync(TestData.TenantId, AttemptId, CancellationToken.None);

        Assert.Equal(Errors.AttemptNotFound.Code, result.Error.Code);
    }

    // ------------------------------------------------------------------ The sweep

    [Fact]
    public async Task The_sweep_scores_every_attempt_without_a_score_and_counts_them()
    {
        TheAttemptIs(Attempt(AttemptStatuses.Submitted));
        _results.GetUnscoredAsync(Now, ResultLimits.SweepBatchSize, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<UnscoredAttemptRecord>>(
            [
                new UnscoredAttemptRecord { TenantId = TestData.TenantId, AttemptId = AttemptId },
            ]));

        var scored = await _service.SweepAsync(CancellationToken.None);

        Assert.Equal(1, scored);
    }

    [Fact]
    public async Task One_attempt_that_fails_does_not_stop_the_sweep()
    {
        var other = Guid.Parse("00000000-0000-7000-8000-000000000f99");
        TheAttemptIs(Attempt(AttemptStatuses.Submitted));
        _attempts.GetAsync(TestData.TenantId, other, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("boom"));
        _results.GetUnscoredAsync(Now, ResultLimits.SweepBatchSize, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<UnscoredAttemptRecord>>(
            [
                new UnscoredAttemptRecord { TenantId = TestData.TenantId, AttemptId = other },
                new UnscoredAttemptRecord { TenantId = TestData.TenantId, AttemptId = AttemptId },
            ]));

        var scored = await _service.SweepAsync(CancellationToken.None);

        Assert.Equal(1, scored);
    }

    // ------------------------------------------------------------------ Scoring again

    private void ThereAreTargets(params Guid[] attemptIds) =>
        _results.GetRescoreTargetsAsync(TestData.TenantId, Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<RescoreTargetRecord>>(
                attemptIds.Select(id => new RescoreTargetRecord { AttemptId = id, TestId = TestId }).ToList()));

    [Fact]
    public async Task Scoring_again_reads_the_key_once_for_the_test_and_tells_the_readers_once()
    {
        var second = Guid.Parse("00000000-0000-7000-8000-000000000f02");
        TheAttemptIs(Attempt(AttemptStatuses.Submitted));
        _attempts.GetAsync(TestData.TenantId, second, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AttemptRecord?>(Attempt(AttemptStatuses.Submitted)));
        _attempts.GetAnswersAsync(TestData.TenantId, second, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<SavedAnswerRecord>>([]));
        ThereAreTargets(AttemptId, second);

        var summary = await _service.RescoreAsync(TestData.TenantId, TestId, null, null, CancellationToken.None);

        Assert.Equal(2, summary.Rescored);
        Assert.Equal(0, summary.Failed);
        await _results.Received(1).GetKeyAsync(TestData.TenantId, TestId, Arg.Any<CancellationToken>());
        await _notifier.Received(1).LeaderboardChangedAsync(TestData.TenantId, TestId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Scoring_again_counts_the_attempts_it_could_not_score_and_goes_on()
    {
        var gone = Guid.Parse("00000000-0000-7000-8000-000000000f03");
        TheAttemptIs(Attempt(AttemptStatuses.Submitted));
        _attempts.GetAsync(TestData.TenantId, gone, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<AttemptRecord?>(null));
        ThereAreTargets(gone, AttemptId);

        var summary = await _service.RescoreAsync(TestData.TenantId, TestId, null, null, CancellationToken.None);

        Assert.Equal(1, summary.Rescored);
        Assert.Equal(1, summary.Failed);
    }

    [Fact]
    public async Task Scoring_again_with_nothing_to_score_does_nothing()
    {
        _results.GetRescoreTargetsAsync(TestData.TenantId, Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<RescoreTargetRecord>>([]));

        var summary = await _service.RescoreAsync(TestData.TenantId, TestId, null, null, CancellationToken.None);

        Assert.Equal(0, summary.Rescored);
        await _notifier.DidNotReceiveWithAnyArgs().LeaderboardChangedAsync(default, default, default);
    }

    [Fact]
    public async Task Progress_is_reported_every_few_attempts()
    {
        TheAttemptIs(Attempt(AttemptStatuses.Submitted));
        var reported = new List<int>();
        ThereAreTargets(Enumerable.Repeat(AttemptId, 30).ToArray());

        await _service.RescoreAsync(
            TestData.TenantId,
            TestId,
            null,
            rescored =>
            {
                reported.Add(rescored);
                return Task.CompletedTask;
            },
            CancellationToken.None);

        Assert.Equal(new[] { 25 }, reported.ToArray());
    }
}

public sealed class ScoringHandlerTests
{
    [Fact]
    public async Task A_submitted_attempt_is_sent_to_scoring()
    {
        var scoring = Substitute.For<IScoringService>();
        scoring.ScoreAttemptAsync(TestData.TenantId, AttemptId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<ScoredAttempt>>(new ScoredAttempt(TestId, StudentId, true)));
        var handler = new ScoringHandler(scoring, NullLogger<ScoringHandler>.Instance);

        await handler.HandleAsync(new AttemptSubmitted(TestData.TenantId, AttemptId, TestId, StudentId, Now), CancellationToken.None);

        await scoring.Received(1).ScoreAttemptAsync(TestData.TenantId, AttemptId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_scoring_that_fails_is_left_to_the_sweep_and_does_not_throw()
    {
        var scoring = Substitute.For<IScoringService>();
        scoring.ScoreAttemptAsync(TestData.TenantId, AttemptId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<ScoredAttempt>>(Errors.AttemptNotFound));
        var handler = new ScoringHandler(scoring, NullLogger<ScoringHandler>.Instance);

        var exception = await Record.ExceptionAsync(() =>
            handler.HandleAsync(new AttemptSubmitted(TestData.TenantId, AttemptId, TestId, StudentId, Now), CancellationToken.None));

        Assert.Null(exception);
    }
}
