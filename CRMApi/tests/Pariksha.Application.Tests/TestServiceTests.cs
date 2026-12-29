using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Catalog;
using Pariksha.Domain.Content;
using Pariksha.Domain.Identity;
using static Pariksha.Application.Tests.AssessmentTestData;

namespace Pariksha.Application.Tests;

public sealed class TestServiceTests
{
    private readonly ITestRepository _tests = Substitute.For<ITestRepository>();
    private readonly ISeriesRepository _series = Substitute.For<ISeriesRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly FakeClock _clock = new();
    private readonly TestService _service;
    private TestWrite? _saved;

    public TestServiceTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.UserId.Returns(TestData.AdminId);
        _currentUser.TenantId.Returns(TestData.TenantId);
        _currentUser.Role.Returns(Roles.InstituteAdmin);

        _series.GetAsync(TestData.TenantId, SeriesId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<SeriesRecord?>(Series()));

        _tests.GetAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TestRecord?>(SavedTest()));
        _tests.GetSectionsAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(SavedSections()));
        _tests.GetQuestionsAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TestQuestionRecord>>([]));
        _tests.GetBatchIdsAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([]));
        Knows([]);

        _tests.SaveAsync(TestData.TenantId, TestData.AdminId, Arg.Do<TestWrite>(write => _saved = write), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));
        _tests.AddQuestionsAsync(
                TestData.TenantId,
                TestData.AdminId,
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        _service = new TestService(
            _tests,
            _series,
            _currentUser,
            _clock,
            new TestDraftValidator(),
            new TestListQueryValidator(),
            new AddQuestionsToTestRequestValidator());
    }

    /// <summary>The questions this institute has. A question that is not here is "not found".</summary>
    private void Knows(IEnumerable<QuestionInfo> questions)
    {
        var all = questions.ToList();
        _tests.GetQuestionInfoAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var asked = call.ArgAt<IReadOnlyCollection<Guid>>(1);
                return Task.FromResult<IReadOnlyList<QuestionInfo>>(all.Where(question => asked.Contains(question.Id)).ToList());
            });
    }

    private void StoredTestIs(TestRecord test) =>
        _tests.GetAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TestRecord?>(test));

    private static void AssertInvalid(Result result, string field)
    {
        Assert.True(result.IsFailure);
        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.True(
            result.Error.Details!.ContainsKey(field),
            $"Expected a problem with \"{field}\" but the details were: {string.Join(", ", result.Error.Details.Keys)}");
    }

    // ---- Reading ----

    [Fact]
    public async Task The_list_asks_for_one_page_and_shows_closed_tests_as_ended()
    {
        _tests.ListAsync(TestData.TenantId, Arg.Any<TestFilter>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new TestPageResult(
                [new TestRow { Id = TestId, Name = "Old test", ExamCode = "jee-main", Status = TestStatuses.Closed }],
                41)));

        var result = await _service.ListAsync(
            new TestListQuery { Status = "all", SeriesId = SeriesId.ToString(), Search = "  mock ", Page = 3, PageSize = 20 },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(41, result.Value.Total);
        Assert.Equal(3, result.Value.Page);
        Assert.Equal(20, result.Value.PageSize);
        Assert.Equal(TestStatuses.Ended, result.Value.Items[0].Status);

        await _tests.Received(1).ListAsync(
            TestData.TenantId,
            Arg.Is<TestFilter>(filter =>
                filter.Status == null && filter.SeriesId == SeriesId && filter.Search == "mock" && filter.Offset == 40 && filter.Limit == 20),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_list_starts_on_the_first_page_with_the_default_size()
    {
        _tests.ListAsync(TestData.TenantId, Arg.Any<TestFilter>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new TestPageResult([], 0)));

        var result = await _service.ListAsync(new TestListQuery { Status = "live" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.Page);
        Assert.Equal(TestLimits.DefaultPageSize, result.Value.PageSize);

        await _tests.Received(1).ListAsync(
            TestData.TenantId,
            Arg.Is<TestFilter>(filter => filter.Status == "live" && filter.Offset == 0 && filter.Limit == TestLimits.DefaultPageSize),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_list_rejects_a_status_it_does_not_know()
    {
        var result = await _service.ListAsync(new TestListQuery { Status = "closed" }, CancellationToken.None);

        AssertInvalid(result, "status");
        await _tests.DidNotReceiveWithAnyArgs().ListAsync(default, default!, default);
    }

    [Fact]
    public async Task A_test_is_loaded_with_its_sections_and_batches()
    {
        var batchId = Guid.CreateVersion7();
        _tests.GetBatchIdsAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([batchId]));

        var result = await _service.GetAsync(TestId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(TestId, result.Value.Id);
        Assert.Equal("jee-main", result.Value.Exam);
        Assert.Equal(new[] { "Physics", "Chemistry", "Mathematics" }, result.Value.Sections.Select(section => section.Name).ToArray());
        Assert.Equal(new[] { batchId }, result.Value.BatchIds.ToArray());
    }

    [Fact]
    public async Task An_unknown_test_is_not_found()
    {
        _tests.GetAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TestRecord?>(null));

        var result = await _service.GetAsync(TestId, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("TEST_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task A_super_admin_without_an_institute_cannot_read_tests()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _service.GetAsync(TestId, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(Errors.TenantRequired.Code, result.Error.Code);
    }

    // ---- Creating ----

    [Fact]
    public async Task A_new_test_is_saved_as_a_draft_with_marks_and_rules_from_the_exam_pattern()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        var result = await _service.CreateAsync(new SaveTestRequest { Test = draft }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var saved = Assert.IsType<TestWrite>(_saved);
        Assert.True(saved.IsNew);
        Assert.Equal(TestStatuses.Draft, saved.Status);
        Assert.Equal("jee-main", saved.ExamCode);
        Assert.Equal(SeriesId, saved.SeriesId);
        Assert.Equal(6, saved.QuestionCount);

        // 300 marks for 75 questions is 4 a question, so 6 questions are 24 marks.
        Assert.Equal(24m, saved.TotalMarks);
        Assert.Equal(TestKinds.Full, saved.Kind);

        Assert.Equal(3, saved.Sections.Count);
        Assert.Equal(new[] { 1, 2, 3 }, saved.Sections.Select(section => section.DisplayOrder).ToArray());
        foreach (var section in saved.Sections)
        {
            var single = Assert.Single(section.Rules, rule => rule.QuestionType == QuestionTypes.Single);
            Assert.Equal(4m, single.MarksCorrect);
            Assert.Equal(1m, single.MarksNegative);
            var numerical = Assert.Single(section.Rules, rule => rule.QuestionType == QuestionTypes.Numerical);
            Assert.Equal(0m, numerical.MarksNegative);
            Assert.Equal(2, section.QuestionIds.Count);
        }
    }

    [Fact]
    public async Task The_settings_a_draft_leaves_out_take_their_defaults()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        await _service.CreateAsync(new SaveTestRequest { Test = draft }, CancellationToken.None);

        var saved = Assert.IsType<TestWrite>(_saved);
        Assert.Equal(AccessModes.Series, saved.AccessMode);
        Assert.Equal(1, saved.MaxAttempts);
        Assert.Equal(ResultsPolicies.Immediate, saved.ResultsPolicy);
        Assert.False(saved.EndAtWindowClose);
        Assert.Empty(saved.BatchIds);

        // The window lasts as long as one attempt.
        Assert.Equal(Opens.AddMinutes(180), saved.ClosesAt);
    }

    [Fact]
    public async Task A_later_closing_time_leaves_the_test_open_longer()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        await _service.CreateAsync(
            new SaveTestRequest { Test = draft with { ClosesAt = Opens.AddDays(2) } },
            CancellationToken.None);

        Assert.Equal(Opens.AddDays(2), Assert.IsType<TestWrite>(_saved).ClosesAt);
    }

    [Fact]
    public async Task An_unfinished_draft_can_be_saved()
    {
        var draft = new TestDraftDto { Name = "Idea", Exam = "jee-main", DurationMinutes = 60 };

        var result = await _service.CreateAsync(new SaveTestRequest { Test = draft }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var saved = Assert.IsType<TestWrite>(_saved);
        Assert.Equal(TestStatuses.Draft, saved.Status);
        Assert.Null(saved.SeriesId);
        Assert.Null(saved.OpensAt);
        Assert.Null(saved.ClosesAt);
        Assert.Equal(0, saved.QuestionCount);
        Assert.Equal(0m, saved.TotalMarks);
        Assert.Empty(saved.Sections);
    }

    [Fact]
    public async Task A_kind_that_is_given_is_kept_and_one_that_is_not_is_worked_out()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        await _service.CreateAsync(new SaveTestRequest { Test = draft with { Kind = TestKinds.Sectional } }, CancellationToken.None);
        Assert.Equal(TestKinds.Sectional, Assert.IsType<TestWrite>(_saved).Kind);

        // One section of the three is a part of the paper, so the classifier calls it sectional or chapter, never full.
        var onePhysicsSection = draft with { Sections = [draft.Sections[0]] };
        await _service.CreateAsync(new SaveTestRequest { Test = onePhysicsSection }, CancellationToken.None);
        Assert.NotEqual(TestKinds.Full, Assert.IsType<TestWrite>(_saved).Kind);
    }

    [Fact]
    public async Task A_test_open_to_batches_takes_the_batches_it_names_once_each()
    {
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        await _service.CreateAsync(
            new SaveTestRequest { Test = draft with { AccessMode = AccessModes.Batches, BatchIds = [first, second, first] } },
            CancellationToken.None);

        var saved = Assert.IsType<TestWrite>(_saved);
        Assert.Equal(AccessModes.Batches, saved.AccessMode);
        Assert.Equal(new[] { first, second }, saved.BatchIds.ToArray());
    }

    [Fact]
    public async Task Batches_are_dropped_when_the_test_is_not_open_to_batches()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        await _service.CreateAsync(
            new SaveTestRequest { Test = draft with { AccessMode = AccessModes.Free, BatchIds = [Guid.CreateVersion7()] } },
            CancellationToken.None);

        Assert.Empty(Assert.IsType<TestWrite>(_saved).BatchIds);
    }

    // ---- Things that make a save fail ----

    [Fact]
    public async Task An_unknown_exam_is_a_validation_error()
    {
        var (draft, _) = CompleteJeeMain();

        var result = await _service.CreateAsync(new SaveTestRequest { Test = draft with { Exam = "cat-mba" } }, CancellationToken.None);

        AssertInvalid(result, "exam");
        await _tests.DidNotReceiveWithAnyArgs().SaveAsync(default, default, default!, default);
    }

    [Fact]
    public async Task A_name_that_is_too_short_is_a_validation_error()
    {
        var (draft, _) = CompleteJeeMain();

        var result = await _service.CreateAsync(new SaveTestRequest { Test = draft with { Name = "  ab " } }, CancellationToken.None);

        AssertInvalid(result, "name");
    }

    [Fact]
    public async Task A_series_of_another_institute_is_refused()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);
        var elsewhere = Guid.CreateVersion7();

        var result = await _service.CreateAsync(
            new SaveTestRequest { Test = draft with { SeriesId = elsewhere.ToString() } },
            CancellationToken.None);

        AssertInvalid(result, "seriesId");
        await _tests.DidNotReceiveWithAnyArgs().SaveAsync(default, default, default!, default);
    }

    [Fact]
    public async Task A_series_id_that_is_not_an_id_is_refused()
    {
        var (draft, _) = CompleteJeeMain();

        var result = await _service.CreateAsync(new SaveTestRequest { Test = draft with { SeriesId = "all" } }, CancellationToken.None);

        AssertInvalid(result, "seriesId");
    }

    [Fact]
    public async Task A_question_that_was_removed_is_reported_in_its_section()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions.Skip(1));

        var result = await _service.CreateAsync(new SaveTestRequest { Test = draft }, CancellationToken.None);

        AssertInvalid(result, "sections[0].questionIds");
        Assert.Contains("1 question was not found", result.Error.Details!["sections[0].questionIds"][0]);
    }

    [Fact]
    public async Task A_question_from_another_exam_group_is_refused()
    {
        var (draft, questions) = CompleteJeeMain();
        var neet = Question("Physics", family: ExamFamilies.Neet, id: questions[0].Id);
        Knows(new[] { neet }.Concat(questions.Skip(1)));

        var result = await _service.CreateAsync(new SaveTestRequest { Test = draft }, CancellationToken.None);

        AssertInvalid(result, "sections[0].questionIds");
        Assert.Contains("different exam group", result.Error.Details!["sections[0].questionIds"][0]);
    }

    [Fact]
    public async Task A_question_of_another_subject_is_refused()
    {
        var (draft, questions) = CompleteJeeMain();
        var chemistry = Question("Chemistry", id: questions[0].Id);
        Knows(new[] { chemistry }.Concat(questions.Skip(1)));

        var result = await _service.CreateAsync(new SaveTestRequest { Test = draft }, CancellationToken.None);

        AssertInvalid(result, "sections[0].questionIds");
        Assert.Contains("not in the subject Physics", result.Error.Details!["sections[0].questionIds"][0]);
    }

    [Fact]
    public async Task A_question_in_two_sections_is_refused()
    {
        var (draft, questions) = CompleteJeeMain();
        var sections = draft.Sections.ToList();
        sections[1] = sections[1] with { QuestionIds = [questions[0].Id, questions[3].Id] };
        Knows(questions);

        var result = await _service.CreateAsync(new SaveTestRequest { Test = draft with { Sections = sections } }, CancellationToken.None);

        AssertInvalid(result, "sections");
    }

    [Fact]
    public async Task A_section_with_more_questions_than_it_needs_is_refused()
    {
        var (draft, questions) = CompleteJeeMain();
        var sections = draft.Sections.ToList();
        sections[0] = sections[0] with { QuestionCount = 1 };
        Knows(questions);

        var result = await _service.CreateAsync(new SaveTestRequest { Test = draft with { Sections = sections } }, CancellationToken.None);

        AssertInvalid(result, "sections[0].questionIds");
    }

    // ---- Scheduling ----

    [Fact]
    public async Task A_complete_test_is_scheduled()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        var result = await _service.ScheduleAsync(null, new ScheduleTestRequest { Test = draft }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var saved = Assert.IsType<TestWrite>(_saved);
        Assert.True(saved.IsNew);
        Assert.Equal(TestStatuses.Scheduled, saved.Status);
    }

    [Fact]
    public async Task A_test_that_already_exists_is_scheduled_under_its_own_id()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        var result = await _service.ScheduleAsync(TestId, new ScheduleTestRequest { Test = draft }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var saved = Assert.IsType<TestWrite>(_saved);
        Assert.False(saved.IsNew);
        Assert.Equal(TestId, saved.Id);
        Assert.Equal(TestStatuses.Scheduled, saved.Status);
    }

    [Fact]
    public async Task A_test_with_gaps_is_not_scheduled_and_the_problems_are_listed()
    {
        var draft = new TestDraftDto
        {
            Name = "JEE Main Full Test 1",
            Exam = "jee-main",
            DurationMinutes = 180,
            Languages = ["en"],
            Sections = [new BuilderSectionDto { Id = "a", Name = "Physics", Subject = "Physics", QuestionCount = 25 }],
        };

        var result = await _service.ScheduleAsync(null, new ScheduleTestRequest { Test = draft }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("TEST_NOT_READY", result.Error.Code);
        var problems = result.Error.Details!["test"];
        Assert.Contains("Choose the test series this test belongs to.", problems);
        Assert.Contains("Choose a date and time for the test to open.", problems);
        Assert.Contains("Add 25 more Physics questions to schedule this test.", problems);
        await _tests.DidNotReceiveWithAnyArgs().SaveAsync(default, default, default!, default);
    }

    [Fact]
    public async Task An_opening_time_that_has_passed_blocks_scheduling()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        var result = await _service.ScheduleAsync(
            null,
            new ScheduleTestRequest { Test = draft with { OpensAt = Now.AddMinutes(-5) } },
            CancellationToken.None);

        Assert.Equal("TEST_NOT_READY", result.Error.Code);
        Assert.Contains("The opening time has already passed. Choose a later time.", result.Error.Details!["test"]);
    }

    [Fact]
    public async Task A_question_that_is_not_published_blocks_scheduling_but_not_saving()
    {
        var (draft, questions) = CompleteJeeMain();
        var unpublished = Question("Physics", QuestionStatuses.Draft, id: questions[0].Id);
        Knows(new[] { unpublished }.Concat(questions.Skip(1)));

        var scheduled = await _service.ScheduleAsync(null, new ScheduleTestRequest { Test = draft }, CancellationToken.None);

        Assert.Equal("TEST_NOT_READY", scheduled.Error.Code);
        Assert.Contains(
            "1 question in this test is not published. Publish it or remove it from the test.",
            scheduled.Error.Details!["test"]);

        var created = await _service.CreateAsync(new SaveTestRequest { Test = draft }, CancellationToken.None);
        Assert.True(created.IsSuccess);
    }

    [Fact]
    public async Task A_test_open_to_batches_needs_a_batch_to_be_scheduled()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        var result = await _service.ScheduleAsync(
            null,
            new ScheduleTestRequest { Test = draft with { AccessMode = AccessModes.Batches } },
            CancellationToken.None);

        Assert.Equal("TEST_NOT_READY", result.Error.Code);
        Assert.Contains("Choose at least one batch, or open the test to the whole series.", result.Error.Details!["test"]);
    }

    [Fact]
    public async Task Sectional_timing_needs_a_time_limit_in_every_section_to_be_scheduled()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        var result = await _service.ScheduleAsync(
            null,
            new ScheduleTestRequest { Test = draft with { TimingMode = TimingModes.Sectional } },
            CancellationToken.None);

        Assert.Equal("TEST_NOT_READY", result.Error.Code);
        Assert.Contains("Set a time limit for Physics.", result.Error.Details!["test"]);
    }

    // ---- Updating ----

    [Fact]
    public async Task An_unknown_test_cannot_be_updated()
    {
        _tests.GetAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TestRecord?>(null));
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        var result = await _service.UpdateAsync(TestId, new SaveTestRequest { Test = draft }, CancellationToken.None);

        Assert.Equal("TEST_NOT_FOUND", result.Error.Code);
    }

    [Theory]
    [InlineData(TestStatuses.Live)]
    [InlineData(TestStatuses.Closed)]
    [InlineData(TestStatuses.Archived)]
    public async Task A_test_that_has_opened_cannot_be_changed(string status)
    {
        StoredTestIs(SavedTest(status));
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        var result = await _service.UpdateAsync(TestId, new SaveTestRequest { Test = draft }, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("TEST_LOCKED", result.Error.Code);
        await _tests.DidNotReceiveWithAnyArgs().SaveAsync(default, default, default!, default);
    }

    [Fact]
    public async Task A_scheduled_test_stays_scheduled_while_a_change_leaves_it_complete()
    {
        StoredTestIs(SavedTest(TestStatuses.Scheduled));
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        var result = await _service.UpdateAsync(
            TestId,
            new SaveTestRequest { Test = draft with { Name = "JEE Main Full Test 1 (revised)" } },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(TestStatuses.Scheduled, Assert.IsType<TestWrite>(_saved).Status);
    }

    [Fact]
    public async Task A_scheduled_test_goes_back_to_a_draft_when_a_change_leaves_it_short()
    {
        StoredTestIs(SavedTest(TestStatuses.Scheduled));
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);
        var sections = draft.Sections.ToList();
        sections[2] = sections[2] with { QuestionIds = [sections[2].QuestionIds[0]] };

        var result = await _service.UpdateAsync(
            TestId,
            new SaveTestRequest { Test = draft with { Sections = sections } },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(TestStatuses.Draft, Assert.IsType<TestWrite>(_saved).Status);
    }

    [Fact]
    public async Task A_draft_that_is_saved_again_stays_a_draft_even_when_complete()
    {
        StoredTestIs(SavedTest(TestStatuses.Draft));
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        await _service.UpdateAsync(TestId, new SaveTestRequest { Test = draft }, CancellationToken.None);

        Assert.Equal(TestStatuses.Draft, Assert.IsType<TestWrite>(_saved).Status);
    }

    [Fact]
    public async Task A_section_keeps_its_id_when_the_test_is_saved_again()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);
        var sections = draft.Sections.ToList();
        sections[0] = sections[0] with { Id = PhysicsSectionId.ToString() };

        // The second section names the same id again, and the third names something that is not an id at all.
        sections[1] = sections[1] with { Id = PhysicsSectionId.ToString() };
        sections[2] = sections[2] with { Id = "not-an-id" };

        await _service.UpdateAsync(TestId, new SaveTestRequest { Test = draft with { Sections = sections } }, CancellationToken.None);

        var written = Assert.IsType<TestWrite>(_saved).Sections;
        Assert.Equal(PhysicsSectionId, written[0].Id);
        Assert.NotEqual(PhysicsSectionId, written[1].Id);
        Assert.NotEqual(PhysicsSectionId, written[2].Id);
        Assert.Equal(3, written.Select(section => section.Id).Distinct().Count());
    }

    [Fact]
    public async Task A_section_id_from_another_test_is_not_taken_over()
    {
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);
        var foreign = Guid.CreateVersion7();
        var sections = draft.Sections.ToList();
        sections[0] = sections[0] with { Id = foreign.ToString() };

        await _service.UpdateAsync(TestId, new SaveTestRequest { Test = draft with { Sections = sections } }, CancellationToken.None);

        Assert.NotEqual(foreign, Assert.IsType<TestWrite>(_saved).Sections[0].Id);
    }

    [Fact]
    public async Task The_settings_a_request_leaves_out_stay_as_they_were()
    {
        StoredTestIs(SavedTest(
            TestStatuses.Draft,
            maxAttempts: 3,
            accessMode: AccessModes.Free,
            resultsPolicy: ResultsPolicies.Manual,
            endAtWindowClose: true));
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        await _service.UpdateAsync(TestId, new SaveTestRequest { Test = draft }, CancellationToken.None);

        var saved = Assert.IsType<TestWrite>(_saved);
        Assert.Equal(3, saved.MaxAttempts);
        Assert.Equal(AccessModes.Free, saved.AccessMode);
        Assert.Equal(ResultsPolicies.Manual, saved.ResultsPolicy);
        Assert.True(saved.EndAtWindowClose);
    }

    [Fact]
    public async Task The_batches_of_a_test_stay_when_a_request_leaves_them_out()
    {
        var batchId = Guid.CreateVersion7();
        StoredTestIs(SavedTest(TestStatuses.Draft, accessMode: AccessModes.Batches));
        _tests.GetBatchIdsAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>([batchId]));
        var (draft, questions) = CompleteJeeMain();
        Knows(questions);

        await _service.UpdateAsync(TestId, new SaveTestRequest { Test = draft }, CancellationToken.None);

        Assert.Equal(new[] { batchId }, Assert.IsType<TestWrite>(_saved).BatchIds.ToArray());
    }

    // ---- Adding questions from the bank ----

    private static readonly Guid PhysicsOne = Guid.Parse("00000000-0000-7000-8000-000000000f01");
    private static readonly Guid PhysicsTwo = Guid.Parse("00000000-0000-7000-8000-000000000f02");
    private static readonly Guid PhysicsThree = Guid.Parse("00000000-0000-7000-8000-000000000f03");
    private static readonly Guid ChemistryOne = Guid.Parse("00000000-0000-7000-8000-000000000f04");
    private static readonly Guid ChemistryDraft = Guid.Parse("00000000-0000-7000-8000-000000000f05");
    private static readonly Guid MathsOne = Guid.Parse("00000000-0000-7000-8000-000000000f06");
    private static readonly Guid NeetPhysics = Guid.Parse("00000000-0000-7000-8000-000000000f07");

    /// <summary>A test of two sections: Physics wants 2 questions and already has PhysicsOne, Chemistry wants 1.</summary>
    private void ATestWithPhysicsAndChemistry(string status = TestStatuses.Draft, int chemistryWants = 1)
    {
        StoredTestIs(SavedTest(status));
        _tests.GetSectionsAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TestSectionRecord>>(
            [
                new TestSectionRecord { Id = PhysicsSectionId, Name = "Physics", SubjectName = "Physics", DisplayOrder = 1, QuestionCount = 2 },
                new TestSectionRecord { Id = ChemistrySectionId, Name = "Chemistry", SubjectName = "Chemistry", DisplayOrder = 2, QuestionCount = chemistryWants },
            ]));
        _tests.GetQuestionsAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TestQuestionRecord>>(
                [new TestQuestionRecord { SectionId = PhysicsSectionId, DisplayOrder = 1, Id = PhysicsOne }]));
    }

    [Fact]
    public async Task Each_question_goes_into_the_section_for_its_subject_and_every_question_is_counted_once()
    {
        ATestWithPhysicsAndChemistry();
        Knows(
        [
            Question("Physics", id: PhysicsOne),
            Question("Physics", id: PhysicsTwo),
            Question("Physics", id: PhysicsThree),
            Question("Chemistry", id: ChemistryOne),
            Question("Chemistry", QuestionStatuses.Draft, id: ChemistryDraft),
            Question("Mathematics", id: MathsOne),
            Question("Physics", family: ExamFamilies.Neet, id: NeetPhysics),
        ]);

        var result = await _service.AddQuestionsAsync(
            TestId,
            new AddQuestionsToTestRequest
            {
                QuestionIds = [PhysicsOne, PhysicsTwo, PhysicsThree, ChemistryOne, ChemistryDraft, MathsOne, NeetPhysics, Guid.CreateVersion7(), PhysicsTwo],
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Added);
        Assert.Equal(1, result.Value.AlreadyInTest);
        Assert.Equal(1, result.Value.SectionFull);
        Assert.Equal(1, result.Value.NotPublished);
        Assert.Equal(2, result.Value.NoMatchingSection);

        await _tests.Received(1).AddQuestionsAsync(
            TestData.TenantId,
            TestData.AdminId,
            TestId,
            Arg.Is<IReadOnlyList<Guid>>(sections => sections.SequenceEqual(new[] { PhysicsSectionId, ChemistrySectionId })),
            Arg.Is<IReadOnlyList<Guid>>(added => added.SequenceEqual(new[] { PhysicsTwo, ChemistryOne })),
            TestStatuses.Draft,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Nothing_is_saved_when_no_question_can_be_added()
    {
        ATestWithPhysicsAndChemistry();
        Knows([Question("Physics", id: PhysicsOne), Question("Mathematics", id: MathsOne)]);

        var result = await _service.AddQuestionsAsync(
            TestId,
            new AddQuestionsToTestRequest { QuestionIds = [PhysicsOne, MathsOne] },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.Added);
        await _tests.DidNotReceiveWithAnyArgs().AddQuestionsAsync(default, default, default, default!, default!, default!, default);
    }

    [Fact]
    public async Task A_scheduled_test_stays_scheduled_when_the_added_questions_complete_it()
    {
        ATestWithPhysicsAndChemistry(TestStatuses.Scheduled);
        Knows([Question("Physics", id: PhysicsTwo), Question("Chemistry", id: ChemistryOne)]);

        await _service.AddQuestionsAsync(
            TestId,
            new AddQuestionsToTestRequest { QuestionIds = [PhysicsTwo, ChemistryOne] },
            CancellationToken.None);

        await _tests.Received(1).AddQuestionsAsync(
            TestData.TenantId,
            TestData.AdminId,
            TestId,
            Arg.Any<IReadOnlyList<Guid>>(),
            Arg.Any<IReadOnlyList<Guid>>(),
            TestStatuses.Scheduled,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_scheduled_test_goes_back_to_a_draft_when_it_is_still_short()
    {
        ATestWithPhysicsAndChemistry(TestStatuses.Scheduled);
        Knows([Question("Physics", id: PhysicsTwo)]);

        await _service.AddQuestionsAsync(
            TestId,
            new AddQuestionsToTestRequest { QuestionIds = [PhysicsTwo] },
            CancellationToken.None);

        await _tests.Received(1).AddQuestionsAsync(
            TestData.TenantId,
            TestData.AdminId,
            TestId,
            Arg.Any<IReadOnlyList<Guid>>(),
            Arg.Any<IReadOnlyList<Guid>>(),
            TestStatuses.Draft,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_general_studies_section_takes_a_question_of_any_subject()
    {
        var historyId = Guid.CreateVersion7();
        StoredTestIs(SavedTest(TestStatuses.Draft));
        _tests.GetSectionsAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TestSectionRecord>>(
            [
                new TestSectionRecord { Id = PhysicsSectionId, Name = "General Studies", SubjectName = ExamPatterns.GeneralStudies, DisplayOrder = 1, QuestionCount = 10 },
            ]));
        Knows([Question("History", family: ExamFamilies.Jee, id: historyId)]);

        var result = await _service.AddQuestionsAsync(TestId, new AddQuestionsToTestRequest { QuestionIds = [historyId] }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.Added);
    }

    [Fact]
    public async Task Questions_cannot_be_added_to_a_test_that_has_opened()
    {
        StoredTestIs(SavedTest(TestStatuses.Live));

        var result = await _service.AddQuestionsAsync(
            TestId,
            new AddQuestionsToTestRequest { QuestionIds = [PhysicsTwo] },
            CancellationToken.None);

        Assert.Equal("TEST_LOCKED", result.Error.Code);
    }

    [Fact]
    public async Task Questions_cannot_be_added_to_an_unknown_test()
    {
        _tests.GetAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TestRecord?>(null));

        var result = await _service.AddQuestionsAsync(
            TestId,
            new AddQuestionsToTestRequest { QuestionIds = [PhysicsTwo] },
            CancellationToken.None);

        Assert.Equal("TEST_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task At_least_one_question_must_be_chosen()
    {
        var result = await _service.AddQuestionsAsync(TestId, new AddQuestionsToTestRequest(), CancellationToken.None);

        AssertInvalid(result, "questionIds");
    }

    [Fact]
    public async Task Too_many_questions_at_once_are_refused()
    {
        var ids = Enumerable.Range(0, TestLimits.MaxAddQuestionIds + 1).Select(_ => Guid.CreateVersion7()).ToList();

        var result = await _service.AddQuestionsAsync(TestId, new AddQuestionsToTestRequest { QuestionIds = ids }, CancellationToken.None);

        AssertInvalid(result, "questionIds");
    }
}
