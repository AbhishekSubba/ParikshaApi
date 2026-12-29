using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Attempts;
using Pariksha.Domain.Identity;
using static Pariksha.Application.Tests.AssessmentTestData;
using static Pariksha.Application.Tests.AttemptTestData;

namespace Pariksha.Application.Tests;

public sealed class AttemptServiceTests
{
    private readonly IAttemptRepository _attempts = Substitute.For<IAttemptRepository>();
    private readonly ITestAccessService _access = Substitute.For<ITestAccessService>();
    private readonly IAttemptAutoSubmitter _autoSubmitter = Substitute.For<IAttemptAutoSubmitter>();
    private readonly IAttemptScheduler _scheduler = Substitute.For<IAttemptScheduler>();
    private readonly IAttemptSubmittedHandler _handler = Substitute.For<IAttemptSubmittedHandler>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FakeClock _clock = new();
    private readonly AttemptService _service;

    public AttemptServiceTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.UserId.Returns(StudentId);
        _currentUser.TenantId.Returns(TestData.TenantId);
        _currentUser.Role.Returns(Roles.Student);

        _handler.HandleAsync(Arg.Any<AttemptSubmitted>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _autoSubmitter.SubmitExpiredAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));

        TheBriefIs(Brief());
        TheStudentMayStart();
        _attempts.GetBriefSectionsAsync(TestData.TenantId, TestId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<BriefSectionRecord>>(
            [
                new BriefSectionRecord { Id = SectionOne, Name = "Physics", DisplayOrder = 1, QuestionCount = 3 },
                new BriefSectionRecord { Id = SectionTwo, Name = "Chemistry", DisplayOrder = 2, QuestionCount = 3 },
            ]));
        _attempts.GetMarkingAsync(TestData.TenantId, TestId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<MarkingRecord>>([Marking("single", 4, 1), Marking("numerical", 4, 0)]));

        _service = new AttemptService(
            _attempts,
            _access,
            _autoSubmitter,
            _scheduler,
            new AttemptSubmissionNotifier([_handler], NullLogger<AttemptSubmissionNotifier>.Instance),
            _currentUser,
            _clock,
            new StartAttemptRequestValidator(),
            new SaveAnswersRequestValidator(),
            new SubmitAttemptRequestValidator(),
            NullLogger<AttemptService>.Instance);
    }

    // ---- Setup helpers ----

    private void TheBriefIs(AttemptBriefRecord? brief) =>
        _attempts.GetBriefAsync(TestData.TenantId, TestId, StudentId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(brief));

    private void TheAccessIs(TestAccessContext? context) =>
        _access.EvaluateAsync(TestData.TenantId, TestId, StudentId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new TestAccessEvaluation(context, TestAccessRules.Decide(context, _clock.UtcNow))));

    private void TheStudentMayStart() => TheAccessIs(AccessContext(isFree: true));

    private void StartingGives(params StartRow[] rows) =>
        _attempts.StartAsync(TestData.TenantId, TestId, StudentId, Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(rows.Select(row => Task.FromResult(row)).First(), rows.Skip(1).Select(row => Task.FromResult(row)).ToArray());

    private static StartRow Started(string code, Guid? attemptId = null, DateTimeOffset? deadline = null, int? grace = 10) =>
        new() { Code = code, AttemptId = attemptId, DeadlineAt = deadline, GraceSeconds = grace };

    private void TheAttemptIs(AttemptRecord? attempt) =>
        _attempts.GetAsync(TestData.TenantId, AttemptId, StudentId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(attempt));

    private static AttemptAnswerDto Answer(int number, params string[] keys) => new()
    {
        QuestionId = QuestionId(number),
        SelectedKeys = keys,
        Status = "answered",
        TimeSpentSeconds = 12,
    };

    // ---- Brief ----

    [Fact]
    public async Task The_brief_describes_the_test_and_says_the_student_can_start()
    {
        var result = await _service.GetBriefAsync(TestId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var brief = result.Value;
        Assert.Equal("JEE Main 2027 · Full Test 01", brief.Name);
        Assert.Equal("JEE Main 2027 Test Series", brief.SeriesLabel);
        Assert.Equal(180, brief.DurationMinutes);
        Assert.Equal(6, brief.TotalQuestions);
        Assert.Equal(24m, brief.TotalMarks);
        Assert.Equal(new[] { "Physics", "Chemistry" }, brief.Sections.Select(section => section.Name).ToArray());
        Assert.Equal(new[] { "single", "numerical" }, brief.Marking.Select(line => line.Type).ToArray());
        Assert.Equal(-1, brief.Marking[0].Wrong);
        Assert.Equal(new[] { "en", "hi" }, brief.Languages.ToArray());
        Assert.True(brief.CanStart);
        Assert.Equal("ok", brief.Reason);
        Assert.Null(brief.AttemptId);
        Assert.False(brief.Finished);
    }

    [Fact]
    public async Task The_brief_of_an_unknown_test_or_a_draft_is_not_found()
    {
        TheBriefIs(null);
        Assert.Equal("TEST_NOT_FOUND", (await _service.GetBriefAsync(TestId, CancellationToken.None)).Error.Code);

        TheBriefIs(Brief(status: TestStatuses.Draft));
        Assert.Equal("TEST_NOT_FOUND", (await _service.GetBriefAsync(TestId, CancellationToken.None)).Error.Code);
    }

    [Fact]
    public async Task A_brief_asked_for_without_an_institute_is_refused()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _service.GetBriefAsync(TestId, CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task A_running_attempt_can_be_resumed_even_when_the_window_has_closed()
    {
        TheBriefIs(Brief(attemptsUsed: 1, running: AttemptId));
        TheAccessIs(AccessContext(closesAt: Now.AddMinutes(-5), isFree: true));

        var brief = (await _service.GetBriefAsync(TestId, CancellationToken.None)).Value;

        Assert.True(brief.CanStart);
        Assert.Equal(AttemptId, brief.AttemptId);
        Assert.False(brief.Finished);
    }

    [Fact]
    public async Task A_finished_attempt_is_offered_for_the_result()
    {
        var lastId = Guid.NewGuid();
        TheBriefIs(Brief(attemptsUsed: 1, last: lastId));

        var brief = (await _service.GetBriefAsync(TestId, CancellationToken.None)).Value;

        Assert.True(brief.Finished);
        Assert.Equal(lastId, brief.AttemptId);
        Assert.True(brief.CanStart, "one attempt of two used, so another can start");
    }

    [Fact]
    public async Task All_attempts_used_means_the_student_cannot_start_and_is_told_why()
    {
        TheBriefIs(Brief(attemptsUsed: 2, last: Guid.NewGuid()));

        var brief = (await _service.GetBriefAsync(TestId, CancellationToken.None)).Value;

        Assert.False(brief.CanStart);
        Assert.Equal("limit_reached", brief.Reason);
        Assert.True(brief.Finished);
    }

    [Theory]
    [InlineData(false, "not_entitled")]
    [InlineData(true, "ok")]
    public async Task The_brief_says_whether_the_series_has_been_bought(bool subscribed, string reason)
    {
        TheAccessIs(AccessContext(subscriptionUntil: subscribed ? Now.AddDays(30) : null));

        var brief = (await _service.GetBriefAsync(TestId, CancellationToken.None)).Value;

        Assert.Equal(subscribed, brief.CanStart);
        Assert.Equal(reason, brief.Reason);
    }

    [Fact]
    public async Task A_test_that_has_not_opened_says_so()
    {
        TheAccessIs(AccessContext(status: TestStatuses.Scheduled, opensAt: Now.AddDays(2), closesAt: Now.AddDays(3), isFree: true));

        var brief = (await _service.GetBriefAsync(TestId, CancellationToken.None)).Value;

        Assert.False(brief.CanStart);
        Assert.Equal("not_open_yet", brief.Reason);
    }

    [Fact]
    public async Task A_test_with_no_questions_cannot_be_started()
    {
        TheBriefIs(Brief(totalQuestions: 0));

        var brief = (await _service.GetBriefAsync(TestId, CancellationToken.None)).Value;

        Assert.False(brief.CanStart);
        Assert.Equal("no_questions", brief.Reason);
    }

    // ---- Start ----

    [Fact]
    public async Task Starting_a_test_creates_the_attempt_and_schedules_the_automatic_submit_after_the_grace()
    {
        var deadline = Now.AddMinutes(180);
        StartingGives(Started("ok", AttemptId, deadline, grace: 10));

        var result = await _service.StartAsync(TestId, new StartAttemptRequest { Language = "hi" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(AttemptId, result.Value.AttemptId);
        await _attempts.Received(1).StartAsync(TestData.TenantId, TestId, StudentId, "hi", Now, Arg.Any<CancellationToken>());
        _scheduler.Received(1).ScheduleAutoSubmit(TestData.TenantId, AttemptId, deadline.AddSeconds(10));
    }

    [Fact]
    public async Task Starting_again_returns_the_running_attempt_and_schedules_nothing_more()
    {
        TheBriefIs(Brief(attemptsUsed: 1, running: AttemptId));
        StartingGives(Started("resumed", AttemptId, Now.AddMinutes(100)));

        var result = await _service.StartAsync(TestId, new StartAttemptRequest(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(AttemptId, result.Value.AttemptId);
        _scheduler.DidNotReceiveWithAnyArgs().ScheduleAutoSubmit(default, default, default);
    }

    [Fact]
    public async Task A_running_attempt_is_resumed_without_asking_whether_the_student_is_still_entitled()
    {
        TheBriefIs(Brief(attemptsUsed: 1, running: AttemptId));
        TheAccessIs(AccessContext(subscriptionUntil: Now.AddMinutes(-1)));
        StartingGives(Started("resumed", AttemptId));

        var result = await _service.StartAsync(TestId, new StartAttemptRequest(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _access.DidNotReceiveWithAnyArgs().EvaluateAsync(default, default, default, default);
    }

    [Fact]
    public async Task A_scheduler_that_fails_does_not_fail_the_start()
    {
        StartingGives(Started("ok", AttemptId, Now.AddMinutes(180)));
        _scheduler.When(scheduler => scheduler.ScheduleAutoSubmit(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTimeOffset>()))
            .Do(_ => throw new InvalidOperationException("Hangfire is down"));

        var result = await _service.StartAsync(TestId, new StartAttemptRequest(), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task A_language_that_is_not_en_or_hi_is_refused_before_anything_happens()
    {
        var result = await _service.StartAsync(TestId, new StartAttemptRequest { Language = "fr" }, CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("language", result.Error.Details!.Keys);
        await _attempts.DidNotReceiveWithAnyArgs().StartAsync(default, default, default, default!, default, default);
    }

    [Theory]
    [InlineData("not_open", "NOT_OPEN")]
    [InlineData("closed", "TEST_CLOSED")]
    [InlineData("limit_reached", "ALREADY_SUBMITTED")]
    [InlineData("empty", "TEST_EMPTY")]
    [InlineData("not_found", "TEST_NOT_FOUND")]
    [InlineData("language", "VALIDATION_FAILED")]
    public async Task The_database_answers_become_the_errors_the_app_expects(string code, string error)
    {
        StartingGives(Started(code));

        var result = await _service.StartAsync(TestId, new StartAttemptRequest(), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(error, result.Error.Code);
    }

    [Fact]
    public async Task A_student_who_has_not_bought_the_series_cannot_start()
    {
        TheAccessIs(AccessContext(subscriptionUntil: null));

        var result = await _service.StartAsync(TestId, new StartAttemptRequest(), CancellationToken.None);

        Assert.Equal("NOT_ENTITLED", result.Error.Code);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
        await _attempts.DidNotReceiveWithAnyArgs().StartAsync(default, default, default, default!, default, default);
    }

    [Fact]
    public async Task A_test_that_has_not_opened_cannot_be_started()
    {
        TheAccessIs(AccessContext(status: TestStatuses.Scheduled, opensAt: Now.AddDays(2), closesAt: Now.AddDays(3), isFree: true));

        var result = await _service.StartAsync(TestId, new StartAttemptRequest(), CancellationToken.None);

        Assert.Equal("NOT_OPEN", result.Error.Code);
        Assert.Equal(ErrorType.Forbidden, result.Error.Type);
    }

    [Fact]
    public async Task A_closed_window_cannot_be_started()
    {
        TheAccessIs(AccessContext(closesAt: Now.AddMinutes(-1), isFree: true));

        var result = await _service.StartAsync(TestId, new StartAttemptRequest(), CancellationToken.None);

        Assert.Equal("TEST_CLOSED", result.Error.Code);
    }

    [Fact]
    public async Task Using_every_attempt_is_reported_as_already_submitted_even_if_the_window_has_closed()
    {
        TheBriefIs(Brief(attemptsUsed: 2, last: Guid.NewGuid()));
        TheAccessIs(AccessContext(closesAt: Now.AddMinutes(-1), isFree: true));

        var result = await _service.StartAsync(TestId, new StartAttemptRequest(), CancellationToken.None);

        Assert.Equal("ALREADY_SUBMITTED", result.Error.Code);
        await _attempts.DidNotReceiveWithAnyArgs().StartAsync(default, default, default, default!, default, default);
    }

    [Fact]
    public async Task A_draft_test_cannot_be_started()
    {
        TheBriefIs(Brief(status: TestStatuses.Draft));

        var result = await _service.StartAsync(TestId, new StartAttemptRequest(), CancellationToken.None);

        Assert.Equal("TEST_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task An_attempt_that_ran_out_of_time_is_submitted_and_a_fresh_one_starts_after_it()
    {
        var expired = Guid.NewGuid();
        _attempts.GetBriefAsync(TestData.TenantId, TestId, StudentId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult<AttemptBriefRecord?>(Brief(attemptsUsed: 1, running: expired)),
                Task.FromResult<AttemptBriefRecord?>(Brief(attemptsUsed: 1, last: expired)));
        StartingGives(
            Started("running_expired", expired, Now.AddMinutes(-5)),
            Started("ok", AttemptId, Now.AddMinutes(180)));

        var result = await _service.StartAsync(TestId, new StartAttemptRequest(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(AttemptId, result.Value.AttemptId);
        await _autoSubmitter.Received(1).SubmitExpiredAsync(TestData.TenantId, expired, Arg.Any<CancellationToken>());
        _scheduler.Received(1).ScheduleAutoSubmit(TestData.TenantId, AttemptId, Arg.Any<DateTimeOffset>());
    }

    [Fact]
    public async Task A_student_whose_old_attempt_expired_still_has_to_be_entitled_for_the_new_one()
    {
        var expired = Guid.NewGuid();
        _attempts.GetBriefAsync(TestData.TenantId, TestId, StudentId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromResult<AttemptBriefRecord?>(Brief(attemptsUsed: 1, running: expired)),
                Task.FromResult<AttemptBriefRecord?>(Brief(attemptsUsed: 1, last: expired)));
        TheAccessIs(AccessContext(subscriptionUntil: Now.AddMinutes(-1)));
        StartingGives(Started("running_expired", expired, Now.AddMinutes(-5)));

        var result = await _service.StartAsync(TestId, new StartAttemptRequest(), CancellationToken.None);

        Assert.Equal("NOT_ENTITLED", result.Error.Code);
    }

    // ---- Session ----

    [Fact]
    public async Task The_session_has_the_paper_the_saved_answers_and_the_server_time()
    {
        TheAttemptIs(Attempt());
        _attempts.GetPaperAsync(TestData.TenantId, TestId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<PaperRow>>(Paper()));
        _attempts.GetAnswersAsync(TestData.TenantId, AttemptId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<SavedAnswerRecord>>(
                [new SavedAnswerRecord { QuestionId = QuestionId(1), SelectedKeys = ["B"], Status = "answered" }]));

        var result = await _service.GetSessionAsync(AttemptId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(6, result.Value.Questions.Count);
        Assert.Equal(Now, result.Value.ServerNow);
        Assert.Equal(new[] { "B" }, Assert.Single(result.Value.Answers).SelectedKeys.ToArray());
    }

    [Fact]
    public async Task Asking_for_an_attempt_that_is_not_yours_looks_like_asking_for_one_that_does_not_exist()
    {
        // The repository only finds an attempt that belongs to the student in the token.
        TheAttemptIs(null);

        var result = await _service.GetSessionAsync(AttemptId, CancellationToken.None);

        Assert.Equal("ATTEMPT_NOT_FOUND", result.Error.Code);
        await _attempts.Received(1).GetAsync(TestData.TenantId, AttemptId, StudentId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_submitted_attempt_has_no_session()
    {
        TheAttemptIs(Attempt(status: AttemptStatuses.Submitted));

        var result = await _service.GetSessionAsync(AttemptId, CancellationToken.None);

        Assert.Equal("ATTEMPT_SUBMITTED", result.Error.Code);
        await _attempts.DidNotReceiveWithAnyArgs().GetPaperAsync(default, default, default);
    }

    [Fact]
    public async Task Inside_the_grace_the_session_is_still_given_so_the_browser_can_send_its_last_answers()
    {
        TheAttemptIs(Attempt(deadline: Now.AddSeconds(-5), graceSeconds: 10));
        _attempts.GetPaperAsync(TestData.TenantId, TestId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<PaperRow>>(Paper()));
        _attempts.GetAnswersAsync(TestData.TenantId, AttemptId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<SavedAnswerRecord>>([]));

        var result = await _service.GetSessionAsync(AttemptId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _autoSubmitter.DidNotReceiveWithAnyArgs().SubmitExpiredAsync(default, default, default);
    }

    [Fact]
    public async Task Past_the_grace_the_attempt_is_submitted_and_reported_as_submitted()
    {
        TheAttemptIs(Attempt(deadline: Now.AddSeconds(-11), graceSeconds: 10));

        var result = await _service.GetSessionAsync(AttemptId, CancellationToken.None);

        Assert.Equal("ATTEMPT_SUBMITTED", result.Error.Code);
        await _autoSubmitter.Received(1).SubmitExpiredAsync(TestData.TenantId, AttemptId, Arg.Any<CancellationToken>());
    }

    // ---- Save ----

    [Fact]
    public async Task Saving_answers_passes_them_on_with_the_clock_and_returns_the_save_time()
    {
        IReadOnlyList<AnswerWrite>? written = null;
        _attempts.SaveAnswersAsync(
                TestData.TenantId,
                AttemptId,
                StudentId,
                Arg.Do<IReadOnlyList<AnswerWrite>>(answers => written = answers),
                Arg.Any<int>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new SaveRow { Code = "ok", SavedAt = Now }));

        var result = await _service.SaveAnswersAsync(
            AttemptId,
            new SaveAnswersRequest { Answers = [Answer(1, "B"), Answer(2, "A", "C")], TabSwitchCount = 2 },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(Now, result.Value.SavedAt);
        Assert.NotNull(written);
        Assert.Equal(2, written!.Count);
        Assert.Equal(new[] { "A", "C" }, written[1].SelectedKeys.ToArray());
        Assert.Equal(12, written[0].TimeSpentSeconds);
        await _attempts.Received(1).SaveAnswersAsync(
            TestData.TenantId, AttemptId, StudentId, Arg.Any<IReadOnlyList<AnswerWrite>>(), 2, Now, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("not_found", "ATTEMPT_NOT_FOUND")]
    [InlineData("submitted", "ATTEMPT_SUBMITTED")]
    [InlineData("ended", "ATTEMPT_ENDED")]
    [InlineData("unknown_question", "VALIDATION_FAILED")]
    public async Task The_save_answers_become_the_errors_the_app_expects(string code, string error)
    {
        _attempts.SaveAnswersAsync(
                TestData.TenantId, AttemptId, StudentId, Arg.Any<IReadOnlyList<AnswerWrite>>(), Arg.Any<int>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new SaveRow { Code = code }));

        var result = await _service.SaveAnswersAsync(AttemptId, new SaveAnswersRequest { Answers = [Answer(1, "A")] }, CancellationToken.None);

        Assert.Equal(error, result.Error.Code);
    }

    [Fact]
    public async Task A_save_after_the_time_is_over_makes_sure_the_attempt_is_submitted()
    {
        _attempts.SaveAnswersAsync(
                TestData.TenantId, AttemptId, StudentId, Arg.Any<IReadOnlyList<AnswerWrite>>(), Arg.Any<int>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new SaveRow { Code = "ended" }));

        await _service.SaveAnswersAsync(AttemptId, new SaveAnswersRequest(), CancellationToken.None);

        await _autoSubmitter.Received(1).SubmitExpiredAsync(TestData.TenantId, AttemptId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Bad_answers_are_refused_with_a_message_for_each_field_and_nothing_is_saved()
    {
        var request = new SaveAnswersRequest
        {
            Answers =
            [
                new AttemptAnswerDto { QuestionId = QuestionId(1), SelectedKeys = ["Z"], Status = "answered" },
                new AttemptAnswerDto { QuestionId = QuestionId(2), Status = "weird" },
            ],
            TabSwitchCount = -1,
        };

        var result = await _service.SaveAnswersAsync(AttemptId, request, CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("answers[0].selectedKeys", result.Error.Details!.Keys);
        Assert.Contains("answers[1].status", result.Error.Details!.Keys);
        Assert.Contains("tabSwitchCount", result.Error.Details!.Keys);
        await _attempts.DidNotReceiveWithAnyArgs().SaveAnswersAsync(default, default, default, default!, default, default, default);
    }

    // ---- Submit ----

    private void SubmitGives(SubmitRow row) =>
        _attempts.SubmitAsync(
                TestData.TenantId, AttemptId, StudentId, Arg.Any<IReadOnlyList<AnswerWrite>>(), Arg.Any<int>(), Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(row));

    [Fact]
    public async Task Submitting_returns_the_time_and_tells_the_handlers_once()
    {
        SubmitGives(new SubmitRow { Code = "ok", SubmittedAt = Now, NewlySubmitted = true, TestId = TestId, StudentId = StudentId });

        var result = await _service.SubmitAsync(
            AttemptId,
            new SubmitAttemptRequest { Answers = [Answer(1, "B")], TabSwitchCount = 1, Reason = "student" },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(AttemptId, result.Value.AttemptId);
        Assert.Equal(Now, result.Value.SubmittedAt);
        await _handler.Received(1).HandleAsync(
            Arg.Is<AttemptSubmitted>(e => e.AttemptId == AttemptId && e.TestId == TestId && e.StudentId == StudentId && e.TenantId == TestData.TenantId && e.SubmittedAt == Now),
            Arg.Any<CancellationToken>());
        await _attempts.Received(1).SubmitAsync(
            TestData.TenantId, AttemptId, StudentId, Arg.Any<IReadOnlyList<AnswerWrite>>(), 1, "student", Now, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submitting_twice_gives_the_same_answer_and_does_not_start_scoring_again()
    {
        var first = Now.AddMinutes(-1);
        SubmitGives(new SubmitRow { Code = "ok", SubmittedAt = first, NewlySubmitted = false, TestId = TestId, StudentId = StudentId });

        var result = await _service.SubmitAsync(AttemptId, new SubmitAttemptRequest(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(first, result.Value.SubmittedAt);
        await _handler.DidNotReceiveWithAnyArgs().HandleAsync(default!, default);
    }

    [Fact]
    public async Task A_handler_that_fails_does_not_undo_the_submit()
    {
        SubmitGives(new SubmitRow { Code = "ok", SubmittedAt = Now, NewlySubmitted = true, TestId = TestId, StudentId = StudentId });
        _handler.HandleAsync(Arg.Any<AttemptSubmitted>(), Arg.Any<CancellationToken>())
            .Returns<Task>(_ => throw new InvalidOperationException("scoring is broken"));

        var result = await _service.SubmitAsync(AttemptId, new SubmitAttemptRequest(), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData("not_found", "ATTEMPT_NOT_FOUND")]
    [InlineData("unknown_question", "VALIDATION_FAILED")]
    public async Task The_submit_answers_become_the_errors_the_app_expects(string code, string error)
    {
        SubmitGives(new SubmitRow { Code = code });

        var result = await _service.SubmitAsync(AttemptId, new SubmitAttemptRequest(), CancellationToken.None);

        Assert.Equal(error, result.Error.Code);
        await _handler.DidNotReceiveWithAnyArgs().HandleAsync(default!, default);
    }

    [Fact]
    public async Task A_reason_that_is_not_one_of_the_three_is_refused()
    {
        var result = await _service.SubmitAsync(AttemptId, new SubmitAttemptRequest { Reason = "because" }, CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.Contains("reason", result.Error.Details!.Keys);
        await _attempts.DidNotReceiveWithAnyArgs().SubmitAsync(default, default, default, default!, default, default!, default, default);
    }
}
