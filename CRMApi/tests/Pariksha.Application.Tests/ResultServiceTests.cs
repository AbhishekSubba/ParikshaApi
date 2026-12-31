using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Results;
using static Pariksha.Application.Tests.AssessmentTestData;
using static Pariksha.Application.Tests.AttemptTestData;
using static Pariksha.Application.Tests.ResultsTestData;

namespace Pariksha.Application.Tests;

public sealed class ResultServiceTests
{
    private readonly IResultRepository _results = Substitute.For<IResultRepository>();
    private readonly IScoringService _scoring = Substitute.For<IScoringService>();
    private readonly IResultsCache _cache = Substitute.For<IResultsCache>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ResultService _service;

    public ResultServiceTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.TenantId.Returns(TestData.TenantId);
        _currentUser.UserId.Returns(StudentId);

        _cache.GetVersionAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(3L));
        _cache.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<string?>(null));
        _cache.SetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        _service = new ResultService(_results, _scoring, _cache, _currentUser, new ReportIssueRequestValidator());
    }

    private void TheSummaryIs(ResultSummaryRecord? summary) =>
        _results.GetSummaryAsync(TestData.TenantId, AttemptId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(summary));

    private static ResultSummaryRecord Summary(string status = "submitted", bool visible = true, bool scored = true) => new()
    {
        AttemptId = AttemptId,
        TestId = TestId,
        StudentId = StudentId,
        Status = status,
        ResultsVisible = visible,
        Scored = scored,
    };

    // ------------------------------------------------------------------ The report

    [Fact]
    public async Task An_attempt_that_is_not_the_students_is_not_found()
    {
        TheSummaryIs(null);

        var result = await _service.GetResultAsync(AttemptId, CancellationToken.None);

        Assert.Equal(Errors.ResultNotFound.Code, result.Error.Code);
    }

    [Fact]
    public async Task An_attempt_still_running_has_no_result_yet()
    {
        TheSummaryIs(Summary(status: "in_progress", scored: false));

        var result = await _service.GetResultAsync(AttemptId, CancellationToken.None);

        Assert.Equal(Errors.NotSubmitted.Code, result.Error.Code);
    }

    [Fact]
    public async Task A_result_the_institute_holds_back_is_not_shown_and_is_not_scored_for_nothing()
    {
        TheSummaryIs(Summary(visible: false, scored: false));

        var result = await _service.GetResultAsync(AttemptId, CancellationToken.None);

        Assert.Equal(Errors.ResultNotPublished.Code, result.Error.Code);
        await _scoring.DidNotReceiveWithAnyArgs().ScoreAttemptAsync(default, default, default);
    }

    [Fact]
    public async Task A_submitted_attempt_without_a_score_is_scored_when_the_student_opens_it()
    {
        TheSummaryIs(Summary(scored: false));
        _scoring.ScoreAttemptAsync(TestData.TenantId, AttemptId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<ScoredAttempt>>(Errors.AttemptNotFound));

        var result = await _service.GetResultAsync(AttemptId, CancellationToken.None);

        await _scoring.Received(1).ScoreAttemptAsync(TestData.TenantId, AttemptId, Arg.Any<CancellationToken>());
        Assert.Equal(Errors.ResultNotFound.Code, result.Error.Code);
    }

    // ------------------------------------------------------------------ The leaderboard

    private void TheBoardHeadIs(string code = "ok", bool visible = true) =>
        _results.GetBoardSummaryAsync(TestData.TenantId, TestId, StudentId, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new BoardSummaryRow
            {
                Code = code,
                TestName = "Full Test 07",
                SeriesLabel = "JEE Main 2027",
                ResultsVisible = visible,
                Rank = 7,
                Total = 120,
                Score = 188,
                MaxScore = 300,
                Percentile = 95.1m,
            }));

    private void TheBoardRowsAre(params BoardRow[] rows) =>
        _results.GetBoardRowsAsync(TestData.TenantId, TestId, StudentId, Arg.Any<string>(), ResultLimits.LeaderboardTop, ResultLimits.LeaderboardAround, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<BoardRow>>(rows));

    private static BoardRow Row(int rank, string name, bool showName = false, bool isYou = false) => new()
    {
        Rank = rank,
        StudentId = isYou ? StudentId : Guid.NewGuid(),
        FullName = name,
        City = "Kota",
        Score = 300 - rank,
        ShowName = showName,
        IsYou = isYou,
    };

    [Fact]
    public async Task The_leaderboard_names_the_test_with_its_series_and_shows_initials_unless_the_student_agreed()
    {
        TheBoardHeadIs();
        TheBoardRowsAre(
            Row(1, "Rahul Deshmukh"),
            Row(2, "Anita Kumari", showName: true),
            Row(3, "Kabir Rao"),
            Row(4, "Isha Nair"),
            Row(5, "Vikram Das"),
            Row(6, "Meera Joshi"),
            Row(7, "Sana Sheikh", isYou: true),
            Row(8, "Dev Patel"));

        var result = await _service.GetLeaderboardAsync(TestId, "all-india", CancellationToken.None);

        Assert.True(result.IsSuccess);
        var view = result.Value;
        Assert.Equal("JEE Main 2027 · Full Test 07", view.TestName);
        Assert.Equal(120, view.TotalStudents);
        Assert.Equal(7, view.You.Rank);
        Assert.Equal(new[] { "R. D.", "Anita Kumari" }, view.Top.Select(entry => entry.DisplayName).Take(2).ToArray());
        Assert.Equal(new[] { 6, 7, 8 }, view.Near.Select(entry => entry.Rank).ToArray());
        Assert.Equal("Sana Sheikh", view.Near.Single(entry => entry.IsYou).DisplayName);
    }

    [Fact]
    public async Task A_leaderboard_with_no_scope_is_the_all_india_one()
    {
        TheBoardHeadIs();
        TheBoardRowsAre(Row(7, "Sana Sheikh", isYou: true));

        var result = await _service.GetLeaderboardAsync(TestId, null, CancellationToken.None);

        Assert.Equal(LeaderboardScopes.AllIndia, result.Value.Scope);
    }

    [Fact]
    public async Task An_unknown_scope_is_refused()
    {
        var result = await _service.GetLeaderboardAsync(TestId, "my-street", CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        await _results.DidNotReceiveWithAnyArgs().GetBoardSummaryAsync(default, default, default, default!, default);
    }

    [Theory]
    [InlineData("no_city", "NO_CITY")]
    [InlineData("no_batch", "NO_BATCH")]
    [InlineData("no_result", "TEST_NOT_FOUND")]
    [InlineData("not_found", "TEST_NOT_FOUND")]
    public async Task What_the_database_cannot_rank_is_reported_with_its_own_code(string code, string expected)
    {
        TheBoardHeadIs(code);

        var result = await _service.GetLeaderboardAsync(TestId, "my-city", CancellationToken.None);

        Assert.Equal(expected, result.Error.Code);
    }

    [Fact]
    public async Task A_leaderboard_the_institute_holds_back_is_not_shown()
    {
        TheBoardHeadIs(visible: false);

        var result = await _service.GetLeaderboardAsync(TestId, "all-india", CancellationToken.None);

        Assert.Equal(Errors.ResultNotPublished.Code, result.Error.Code);
        await _results.DidNotReceiveWithAnyArgs().GetBoardRowsAsync(default, default, default, default!, default, default, default);
    }

    [Fact]
    public async Task A_leaderboard_is_stored_under_the_version_of_the_test_and_read_back_from_there()
    {
        TheBoardHeadIs();
        TheBoardRowsAre(Row(7, "Sana Sheikh", isYou: true));
        string? storedKey = null;
        string? storedValue = null;
        _cache.SetAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                storedKey = call.ArgAt<string>(0);
                storedValue = call.ArgAt<string>(1);
                return Task.CompletedTask;
            });

        await _service.GetLeaderboardAsync(TestId, "all-india", CancellationToken.None);

        Assert.NotNull(storedKey);
        Assert.EndsWith(":v3", storedKey);
        Assert.Contains(StudentId.ToString("N"), storedKey);

        // The next request finds the copy and does not go to the database.
        _cache.GetAsync(storedKey, Arg.Any<CancellationToken>()).Returns(Task.FromResult(storedValue));
        _results.ClearReceivedCalls();

        var again = await _service.GetLeaderboardAsync(TestId, "all-india", CancellationToken.None);

        Assert.True(again.IsSuccess);
        Assert.Equal(7, again.Value.You.Rank);
        await _results.DidNotReceiveWithAnyArgs().GetBoardSummaryAsync(default, default, default, default!, default);
    }

    [Fact]
    public async Task A_cached_copy_that_cannot_be_read_is_the_same_as_none()
    {
        TheBoardHeadIs();
        TheBoardRowsAre(Row(7, "Sana Sheikh", isYou: true));
        _cache.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<string?>("{not json"));

        var result = await _service.GetLeaderboardAsync(TestId, "all-india", CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _results.Received(1).GetBoardSummaryAsync(TestData.TenantId, TestId, StudentId, "all-india", Arg.Any<CancellationToken>());
    }

    // ------------------------------------------------------------------ A note about a question

    [Fact]
    public async Task A_report_with_a_bad_category_is_refused()
    {
        var result = await _service.ReportIssueAsync(AttemptId, QuestionOne, new ReportIssueRequest { Category = "rude", Note = "The answer given is not right" }, CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        await _results.DidNotReceiveWithAnyArgs().CreateIssueAsync(default, default, default, default, default!, default!, default);
    }

    [Fact]
    public async Task A_report_with_a_short_note_is_refused()
    {
        var result = await _service.ReportIssueAsync(AttemptId, QuestionOne, new ReportIssueRequest { Category = "typo", Note = "bad" }, CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Theory]
    [InlineData("ok", null)]
    [InlineData("not_found", "RESULT_NOT_FOUND")]
    [InlineData("not_in_attempt", "QUESTION_NOT_IN_ATTEMPT")]
    [InlineData("hidden", "RESULT_NOT_PUBLISHED")]
    public async Task A_report_is_saved_for_the_student_with_the_note_trimmed(string code, string? expectedError)
    {
        _results.CreateIssueAsync(TestData.TenantId, StudentId, AttemptId, QuestionOne, "wrong-key", "I think B is the answer", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(code));

        var result = await _service.ReportIssueAsync(
            AttemptId,
            QuestionOne,
            new ReportIssueRequest { Category = "wrong-key", Note = "  I think B is the answer  " },
            CancellationToken.None);

        if (expectedError is null)
        {
            Assert.True(result.IsSuccess);
        }
        else
        {
            Assert.Equal(expectedError, result.Error.Code);
        }
    }
}
