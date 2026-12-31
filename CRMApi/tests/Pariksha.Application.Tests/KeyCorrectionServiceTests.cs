using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Content;
using Pariksha.Domain.Results;
using static Pariksha.Application.Tests.AssessmentTestData;
using static Pariksha.Application.Tests.ResultsTestData;

namespace Pariksha.Application.Tests;

public sealed class KeyCorrectionServiceTests
{
    private readonly IResultRepository _results = Substitute.For<IResultRepository>();
    private readonly ITestRepository _tests = Substitute.For<ITestRepository>();
    private readonly IScoringService _scoring = Substitute.For<IScoringService>();
    private readonly IRescoreScheduler _scheduler = Substitute.For<IRescoreScheduler>();
    private readonly IResultsCache _cache = Substitute.For<IResultsCache>();
    private readonly IResultsNotifier _notifier = Substitute.For<IResultsNotifier>();
    private readonly IRichTextSanitizer _sanitizer = Substitute.For<IRichTextSanitizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FakeClock _clock = new();
    private readonly KeyCorrectionService _service;

    public KeyCorrectionServiceTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.TenantId.Returns(TestData.TenantId);
        _currentUser.UserId.Returns(TestData.AdminId);

        _results.UpdateCorrectionProgressAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _cache.BumpVersionAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _notifier.LeaderboardChangedAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _scoring.RescoreAsync(TestData.TenantId, Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<Func<int, Task>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RescoreSummary(40, 0)));

        _sanitizer.Sanitize(Arg.Any<string?>()).Returns(call => (call.ArgAt<string?>(0) ?? string.Empty).Replace("<script>x</script>", string.Empty));

        _service = new KeyCorrectionService(
            _results,
            _tests,
            _scoring,
            _scheduler,
            _cache,
            _notifier,
            _sanitizer,
            _currentUser,
            _clock,
            new CorrectKeyRequestValidator(),
            NullLogger<KeyCorrectionService>.Instance);
    }

    private static CorrectKeyRequest Request(string[]? keys = null, double? numeric = null, double? tolerance = null, string reason = "The printed key was wrong") =>
        new() { CorrectKeys = keys, NumericAnswer = numeric, NumericTolerance = tolerance, Reason = reason };

    private void TheDatabaseSays(string code, int attempts = 0, Guid? correctionId = null) =>
        _results.CorrectKeyAsync(
                TestData.TenantId, QuestionOne, TestData.AdminId, Arg.Any<IReadOnlyList<string>?>(), Arg.Any<double?>(), Arg.Any<double?>(), Arg.Any<IReadOnlyList<AlternateAnswer>?>(), Arg.Any<bool?>(), Arg.Any<string?>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new CorrectKeyRow { Code = code, CorrectionId = correctionId, AttemptsToRescore = attempts }));

    // ------------------------------------------------------------------ Correct the key

    [Fact]
    public async Task A_request_with_neither_keys_nor_a_number_is_refused_before_the_database_is_asked()
    {
        var result = await _service.CorrectKeyAsync(QuestionOne, Request(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        await _results.DidNotReceiveWithAnyArgs().CorrectKeyAsync(default, default, default, default, default, default, default, default, default, default!, default, default);
    }

    [Fact]
    public async Task A_request_with_both_keys_and_a_number_is_refused()
    {
        var result = await _service.CorrectKeyAsync(QuestionOne, Request(["B"], 4.5), CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public async Task A_reason_that_is_too_short_is_refused()
    {
        var result = await _service.CorrectKeyAsync(QuestionOne, Request(["B"], reason: "typo"), CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Theory]
    [InlineData("not_found", "QUESTION_NOT_FOUND")]
    [InlineData("not_locked", "QUESTION_NOT_LOCKED")]
    [InlineData("no_change", "KEY_UNCHANGED")]
    [InlineData("invalid_keys", "KEY_INVALID")]
    public async Task What_the_database_refuses_is_reported_with_its_own_code(string code, string expected)
    {
        TheDatabaseSays(code);

        var result = await _service.CorrectKeyAsync(QuestionOne, Request(["B"]), CancellationToken.None);

        Assert.Equal(expected, result.Error.Code);
        _scheduler.DidNotReceiveWithAnyArgs().TryEnqueue(default, default, default, default);
    }

    [Fact]
    public async Task A_correction_is_scored_again_in_the_background_when_a_job_can_be_queued()
    {
        TheDatabaseSays("ok", attempts: 40, correctionId: CorrectionId);
        _scheduler.TryEnqueue(TestData.TenantId, Arg.Is<Guid?>(id => id == null), QuestionOne, CorrectionId).Returns(true);

        var result = await _service.CorrectKeyAsync(QuestionOne, Request(["B"]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(CorrectionId, result.Value.CorrectionId);
        Assert.Equal(40, result.Value.AttemptsToRescore);
        Assert.False(result.Value.Finished);
        await _scoring.DidNotReceiveWithAnyArgs().RescoreAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task When_nothing_can_be_queued_the_attempts_are_scored_again_inside_the_request()
    {
        TheDatabaseSays("ok", attempts: 40, correctionId: CorrectionId);
        _scheduler.TryEnqueue(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<Guid?>()).Returns(false);

        var result = await _service.CorrectKeyAsync(QuestionOne, Request(["B"]), CancellationToken.None);

        Assert.True(result.Value.Finished);
        await _scoring.Received(1).RescoreAsync(TestData.TenantId, Arg.Any<Guid?>(), QuestionOne, Arg.Any<Func<int, Task>?>(), Arg.Any<CancellationToken>());
        await _results.Received(1).UpdateCorrectionProgressAsync(TestData.TenantId, CorrectionId, 40, true, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_queue_that_throws_falls_back_to_scoring_inside_the_request()
    {
        TheDatabaseSays("ok", attempts: 3, correctionId: CorrectionId);
        _scheduler.TryEnqueue(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<Guid?>()).Throws(new InvalidOperationException("storage is down"));

        var result = await _service.CorrectKeyAsync(QuestionOne, Request(["B"]), CancellationToken.None);

        Assert.True(result.Value.Finished);
    }

    [Fact]
    public async Task A_correction_with_no_attempts_to_score_is_finished_at_once()
    {
        TheDatabaseSays("ok", attempts: 0, correctionId: CorrectionId);

        var result = await _service.CorrectKeyAsync(QuestionOne, Request(numeric: 12.5, tolerance: 0.1), CancellationToken.None);

        Assert.True(result.Value.Finished);
        _scheduler.DidNotReceiveWithAnyArgs().TryEnqueue(default, default, default, default);
        await _results.Received(1).UpdateCorrectionProgressAsync(TestData.TenantId, CorrectionId, Arg.Is<int>(rescored => rescored == 0), true, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_new_keys_are_sent_sorted_and_the_reason_trimmed()
    {
        TheDatabaseSays("ok", attempts: 0, correctionId: CorrectionId);

        await _service.CorrectKeyAsync(QuestionOne, Request(["C", "A"], reason: "  The printed key was wrong  "), CancellationToken.None);

        await _results.Received(1).CorrectKeyAsync(
            TestData.TenantId,
            QuestionOne,
            TestData.AdminId,
            Arg.Is<IReadOnlyList<string>?>(keys => keys != null && keys.SequenceEqual(new[] { "A", "C" })),
            Arg.Any<double?>(),
            Arg.Any<double?>(),
            null,
            null,
            null,
            "The printed key was wrong",
            Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Dropping_a_question_leaves_its_answer_alone_and_scores_again()
    {
        TheDatabaseSays("ok", attempts: 0, correctionId: CorrectionId);

        var result = await _service.CorrectKeyAsync(
            QuestionOne,
            Request() with { MarksToAll = true, AlternateAnswers = [new AlternateAnswerDto { Keys = ["D", "A"] }] },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _results.Received(1).CorrectKeyAsync(
            TestData.TenantId, QuestionOne, TestData.AdminId, null, null, null,
            Arg.Is<IReadOnlyList<AlternateAnswer>?>(answers => answers!.Single().Canonical == "A,D"),
            true, Arg.Is<string?>(html => html == null), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_new_solution_is_cleaned_and_saved_with_the_answer()
    {
        TheDatabaseSays("ok", attempts: 0, correctionId: CorrectionId);

        var result = await _service.CorrectKeyAsync(
            QuestionOne, Request(["C"]) with { Solution = new RichTextDto { Html = "<p>It is C.</p><script>x</script>" } }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _results.Received(1).CorrectKeyAsync(
            TestData.TenantId, QuestionOne, TestData.AdminId, Arg.Any<IReadOnlyList<string>?>(), null, null, null, null,
            "<p>It is C.</p>", Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("<p> </p>")]
    [InlineData("<script>x</script>")]
    public async Task A_solution_with_nothing_in_it_is_refused_before_the_database_is_asked(string html)
    {
        var result = await _service.CorrectKeyAsync(QuestionOne, Request(["C"]) with { Solution = new RichTextDto { Html = html } }, CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        await _results.DidNotReceiveWithAnyArgs().CorrectKeyAsync(default, default, default, default, default, default, default, default, default, default!, default, default);
    }

    [Fact]
    public async Task Someone_without_an_institute_cannot_correct_a_key()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _service.CorrectKeyAsync(QuestionOne, Request(["B"]), CancellationToken.None);

        Assert.Equal(Errors.TenantRequired.Code, result.Error.Code);
    }

    // ------------------------------------------------------------------ The rescore job

    [Fact]
    public async Task The_rescore_job_marks_the_correction_finished_when_every_attempt_was_scored()
    {
        await _service.RunRescoreAsync(TestData.TenantId, null, QuestionOne, CorrectionId, CancellationToken.None);

        await _results.Received(1).UpdateCorrectionProgressAsync(TestData.TenantId, CorrectionId, 40, true, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_rescore_job_leaves_the_correction_open_when_some_attempts_failed()
    {
        _scoring.RescoreAsync(TestData.TenantId, Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<Func<int, Task>?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new RescoreSummary(38, 2)));

        await _service.RunRescoreAsync(TestData.TenantId, null, QuestionOne, CorrectionId, CancellationToken.None);

        await _results.Received(1).UpdateCorrectionProgressAsync(TestData.TenantId, CorrectionId, 38, Arg.Is<bool>(finished => !finished), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_rescore_of_a_whole_test_has_no_correction_to_report_to()
    {
        await _service.RunRescoreAsync(TestData.TenantId, TestId, null, null, CancellationToken.None);

        await _results.DidNotReceiveWithAnyArgs().UpdateCorrectionProgressAsync(default, default, default, default, default, default);
    }

    // ------------------------------------------------------------------ Score a test again

    [Fact]
    public async Task Scoring_a_test_again_needs_the_test_to_exist()
    {
        _tests.GetAsync(TestData.TenantId, TestId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<TestRecord?>(null));

        var result = await _service.RescoreTestAsync(TestId, CancellationToken.None);

        Assert.Equal(Errors.TestNotFound.Code, result.Error.Code);
    }

    [Fact]
    public async Task Scoring_a_test_again_is_queued_when_it_can_be_and_otherwise_done_now()
    {
        _tests.GetAsync(TestData.TenantId, TestId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<TestRecord?>(SavedTest()));
        _scheduler.TryEnqueue(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<Guid?>()).Returns(true, false);

        var queued = await _service.RescoreTestAsync(TestId, CancellationToken.None);
        var now = await _service.RescoreTestAsync(TestId, CancellationToken.None);

        Assert.True(queued.Value.Queued);
        Assert.Equal(0, queued.Value.Rescored);
        Assert.False(now.Value.Queued);
        Assert.Equal(40, now.Value.Rescored);
    }

    // ------------------------------------------------------------------ Release results

    [Fact]
    public async Task Releasing_results_makes_the_leaderboards_stale_and_tells_the_readers()
    {
        _results.PublishResultsAsync(TestData.TenantId, TestId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult("ok"));

        var result = await _service.PublishResultsAsync(TestId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(TestId, result.Value.TestId);
        await _cache.Received(1).BumpVersionAsync(TestData.TenantId, TestId, Arg.Any<CancellationToken>());
        await _notifier.Received(1).LeaderboardChangedAsync(TestData.TenantId, TestId, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("not_found", "TEST_NOT_FOUND")]
    [InlineData("not_finished", "TEST_NOT_ENDED")]
    public async Task Results_of_a_missing_or_running_test_are_not_released(string code, string expected)
    {
        _results.PublishResultsAsync(TestData.TenantId, TestId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(code));

        var result = await _service.PublishResultsAsync(TestId, CancellationToken.None);

        Assert.Equal(expected, result.Error.Code);
        await _cache.DidNotReceiveWithAnyArgs().BumpVersionAsync(default, default, default);
    }
}
