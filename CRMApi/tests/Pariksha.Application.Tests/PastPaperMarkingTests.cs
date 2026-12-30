using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Attempts;
using Pariksha.Domain.Catalog;
using Pariksha.Domain.Content;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Results;
using static Pariksha.Application.Tests.AssessmentTestData;

namespace Pariksha.Application.Tests;

/// <summary>Tests that carry the marks of a paper of an earlier year, from the builder to the score.</summary>
public sealed class PastPaperMarkingTests
{
    private readonly ITestRepository _tests = Substitute.For<ITestRepository>();
    private readonly TestService _service;
    private readonly List<QuestionInfo> _bank = [];
    private IReadOnlyList<SectionRuleRecord> _savedRules = [];
    private IReadOnlyList<TestSectionRecord> _savedSections = SavedSections();
    private TestRecord _stored = SavedTest();
    private TestWrite? _saved;
    private IReadOnlyList<Guid> _addedTo = [];

    public PastPaperMarkingTests()
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.UserId.Returns(TestData.AdminId);
        user.TenantId.Returns(TestData.TenantId);
        user.Role.Returns(Roles.Admin);

        var series = Substitute.For<ISeriesRepository>();
        series.GetAsync(TestData.TenantId, SeriesId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<SeriesRecord?>(Series()));

        _tests.GetAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult<TestRecord?>(_stored));
        _tests.GetSectionsAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(_savedSections));
        _tests.GetSectionRulesAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(_savedRules));
        _tests.GetQuestionsAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TestQuestionRecord>>([]));
        _tests.GetBatchIdsAsync(TestData.TenantId, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<Guid>>([]));
        _tests.GetQuestionInfoAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<IReadOnlyList<QuestionInfo>>(
                _bank.Where(question => call.ArgAt<IReadOnlyCollection<Guid>>(1).Contains(question.Id)).ToList()));
        _tests.SaveAsync(TestData.TenantId, TestData.AdminId, Arg.Do<TestWrite>(write => _saved = write), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));
        _tests.AddQuestionsAsync(
                TestData.TenantId, TestData.AdminId, Arg.Any<Guid>(), Arg.Do<IReadOnlyList<Guid>>(ids => _addedTo = ids), Arg.Any<IReadOnlyList<Guid>>(),
                Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Success()));

        _service = new TestService(
            _tests, series, Substitute.For<ITeacherSubjectRepository>(), user, new FakeClock(), new TestDraftValidator(), new TestListQueryValidator(),
            new AddQuestionsToTestRequestValidator(), new RequestChangesRequestValidator());
    }

    private static SectionMarkingDto Line(string type, decimal correct, decimal wrong, decimal? partial = null) =>
        new() { Type = type, Correct = correct, Wrong = wrong, PartialPerOption = partial };

    private Guid InBank(string subject, string type)
    {
        var question = Question(subject, type: type);
        _bank.Add(question);
        return question.Id;
    }

    /// <summary>A whole paper, with a question in every place.</summary>
    private TestDraftDto DraftOf(string code)
    {
        var paper = PaperTemplates.All.Single(template => template.Code == code);
        return new TestDraftDto
        {
            Name = "JEE Advanced 2018 · Paper 1",
            SeriesId = SeriesId.ToString(),
            Exam = paper.ExamCode,
            DurationMinutes = paper.DurationMinutes,
            Languages = ["en"],
            Sections = paper.Sections
                .Select((section, index) => new BuilderSectionDto
                {
                    Id = $"new-{index}",
                    Name = section.Name,
                    Subject = section.Subject,
                    QuestionCount = section.QuestionCount,
                    MaxAttemptQuestions = section.MaxAttempt,
                    Marking = [Line(section.QuestionType, section.Marking.Correct, -section.Marking.Lost, section.Marking.PartialPerOption)],
                    QuestionIds = Enumerable.Range(0, section.QuestionCount).Select(_ => InBank(section.Subject, section.QuestionType)).ToList(),
                })
                .ToList(),
        };
    }

    private Task<Result<TestDetailDto>> CreateAsync(TestDraftDto draft) =>
        _service.CreateAsync(new SaveTestRequest { Test = draft }, CancellationToken.None);

    public static TheoryData<string, decimal> Papers()
    {
        var data = new TheoryData<string, decimal>();
        foreach (var paper in PaperTemplates.All)
        {
            data.Add(paper.Code, paper.TotalMarks);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Papers))]
    public async Task Every_paper_can_be_saved_with_its_own_marks_and_total(string code, decimal marks)
    {
        var result = await CreateAsync(DraftOf(code));

        Assert.True(result.IsSuccess);
        Assert.Equal(marks, _saved!.TotalMarks);
        Assert.Equal(TestKinds.Full, _saved.Kind);
    }

    [Fact]
    public async Task The_2018_paper_is_saved_with_partial_marks_only_for_several_right_options()
    {
        await CreateAsync(DraftOf("jee-advanced-2018-1"));

        Assert.Equal(new SectionRuleWrite(QuestionTypes.Multiple, 4, 2, 0, true, 1), Assert.Single(_saved!.Sections[0].Rules));
        Assert.Equal(new SectionRuleWrite(QuestionTypes.Numerical, 3, 0, 0, false, null), Assert.Single(_saved.Sections[1].Rules));

        // A question on a passage is marked like a single one.
        Assert.Equal(
            new[] { new SectionRuleWrite(QuestionTypes.Single, 3, 1, 0, false, null), new SectionRuleWrite(QuestionTypes.Passage, 3, 1, 0, false, null) },
            _saved.Sections[2].Rules);
    }

    /// <summary>The rules the service saved, read back the way scoring reads them.</summary>
    [Theory]
    [InlineData("jee-advanced-2018-1", "A,B,C", 4)]
    [InlineData("jee-advanced-2018-1", "A,B", 2)]
    [InlineData("jee-advanced-2018-1", "A", 1)]
    [InlineData("jee-advanced-2018-1", "A,D", -2)]
    [InlineData("jee-advanced-2018-1", "", 0)]
    [InlineData("jee-advanced-2019-2", "A,B", 2)]
    [InlineData("jee-advanced-2019-2", "A,D", -1)]
    public async Task The_saved_marks_score_as_the_paper_says(string code, string chosen, decimal marks)
    {
        await CreateAsync(DraftOf(code));
        var section = _saved!.Sections[0];
        var rule = Assert.Single(section.Rules);
        var question = new ScoringQuestion(
            section.QuestionIds[0], section.Id, section.Name, 1, 1, null, rule.QuestionType, rule.MarksCorrect, rule.MarksNegative, rule.UnattemptedMarks,
            rule.PartialMarksPerOption, null, null, "Physics", "Optics", "hard", null, ["A", "B", "C", "D"], new HashSet<string> { "A", "B", "C" });
        var answer = new SavedAnswerRecord
        {
            QuestionId = question.QuestionId,
            SelectedKeys = chosen.Split(',', StringSplitOptions.RemoveEmptyEntries),
            Status = "answered",
        };

        Assert.Equal(marks, Scorer.Score([question], [answer], 1, false, false).Score);
    }

    [Fact]
    public async Task Answer_any_five_of_ten_is_saved_with_the_section()
    {
        await CreateAsync(DraftOf("jee-main-2024"));

        Assert.Equal(new int?[] { null, 5, null, 5, null, 5 }, _saved!.Sections.Select(section => section.MaxAttemptQuestions));
        Assert.Equal(300m, _saved.TotalMarks);
        Assert.Equal(90, _saved.QuestionCount);
    }

    [Fact]
    public async Task A_limit_no_paper_had_is_refused()
    {
        var draft = DraftOf("jee-main-2024");
        var sections = draft.Sections.ToList();
        sections[1] = sections[1] with { MaxAttemptQuestions = 7 };

        var result = await CreateAsync(draft with { Sections = sections });

        Assert.Contains("sections[1].maxAttemptQuestions", result.Error.Details!.Keys);
        Assert.Null(_saved);
    }

    [Theory]
    [InlineData(10, 5)]
    [InlineData(5, null)]
    public async Task A_saved_limit_stays_for_an_app_that_does_not_know_it_until_the_section_shrinks(int questions, int? limit)
    {
        _savedSections = [new TestSectionRecord { Id = PhysicsSectionId, Name = "Physics", SubjectName = "Physics", DisplayOrder = 1, QuestionCount = 10, MaxAttemptQuestions = 5 }];
        var draft = DraftOf("jee-main-2019") with
        {
            Sections = [new BuilderSectionDto { Id = PhysicsSectionId.ToString(), Name = "Physics", Subject = "Physics", QuestionCount = questions }],
        };

        var result = await _service.UpdateAsync(TestId, new SaveTestRequest { Test = draft }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(limit, Assert.Single(_saved!.Sections).MaxAttemptQuestions);
        Assert.Equal(20m, _saved.TotalMarks);
    }

    [Fact]
    public async Task The_year_and_the_paper_are_saved_kept_and_taken_away()
    {
        async Task<(int?, int?)> Save(int? year, int? paper)
        {
            var draft = DraftOf("jee-main-2019") with { ExamYear = year, PaperNo = paper };
            Assert.True((await _service.UpdateAsync(TestId, new SaveTestRequest { Test = draft }, CancellationToken.None)).IsSuccess);
            return (_saved!.ExamYear, _saved.PaperNo);
        }

        _stored = new TestRecord { Id = TestId, ExamCode = "jee-main", Family = "jee", Status = "draft", StoredStatus = "draft", ExamYear = 2018, PaperNo = 2 };

        Assert.Equal((2019, 1), await Save(2019, 1));
        Assert.Equal((2019, null), await Save(2019, null));
        Assert.Equal((2018, 2), await Save(null, null));
        Assert.Equal((null, null), await Save(0, null));
    }

    [Theory]
    [InlineData(2018, 1, true)]
    [InlineData(2018, null, true)]
    [InlineData(0, null, true)]
    [InlineData(null, null, true)]
    [InlineData(18, null, false)]
    [InlineData(2018, 0, false)]
    [InlineData(null, 1, false)]
    [InlineData(0, 1, false)]
    public void A_paper_number_goes_with_a_real_year(int? year, int? paper, bool valid)
    {
        var draft = new TestDraftDto { Name = "A paper", Exam = "jee-main", DurationMinutes = 180, ExamYear = year, PaperNo = paper };

        Assert.Equal(valid, new TestDraftValidator().Validate(draft).IsValid);
    }

    [Fact]
    public async Task Marks_that_no_paper_used_are_refused()
    {
        var draft = DraftOf("jee-advanced-2018-1");
        var sections = draft.Sections.ToList();
        sections[1] = sections[1] with { Marking = [Line(QuestionTypes.Numerical, 50, 0)] };

        var result = await CreateAsync(draft with { Sections = sections });

        Assert.True(result.IsFailure);
        Assert.Contains("sections[1].marking", result.Error.Details!.Keys);
        Assert.Null(_saved);
    }

    [Fact]
    public async Task A_question_of_another_type_is_refused_when_a_subject_has_several_sections()
    {
        var draft = DraftOf("jee-advanced-2018-1");
        var sections = draft.Sections.ToList();
        sections[0] = sections[0] with { QuestionIds = [InBank("Physics", QuestionTypes.Numerical)] };

        var result = await CreateAsync(draft with { Sections = sections });

        Assert.True(result.IsFailure);
        Assert.Contains("sections[0].questionIds", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task A_test_saved_before_the_pattern_changed_keeps_its_marks()
    {
        // JEE Main took nothing off for a wrong numerical answer when this test was made.
        _savedRules =
        [
            new SectionRuleRecord { SectionId = PhysicsSectionId, QuestionType = QuestionTypes.Single, MarksCorrect = 4, MarksNegative = 1 },
            new SectionRuleRecord { SectionId = PhysicsSectionId, QuestionType = QuestionTypes.Numerical, MarksCorrect = 4, MarksNegative = 0 },
        ];
        var (draft, questions) = CompleteJeeMain();
        _bank.AddRange(questions);
        var sections = draft.Sections.ToList();
        sections[0] = sections[0] with { Id = PhysicsSectionId.ToString() };

        // An app that does not know about marking leaves it out. One that does sends back what it was given.
        foreach (var marking in new IReadOnlyList<SectionMarkingDto>?[] { null, [Line("single", 4, -1), Line("numerical", 4, 0)] })
        {
            sections[0] = sections[0] with { Marking = marking };
            var result = await _service.UpdateAsync(TestId, new SaveTestRequest { Test = draft with { Sections = sections } }, CancellationToken.None);

            Assert.True(result.IsSuccess);
            Assert.Equal(0m, _saved!.Sections[0].Rules.Single(rule => rule.QuestionType == QuestionTypes.Numerical).MarksNegative);
            Assert.Equal(1m, _saved.Sections[1].Rules.Single(rule => rule.QuestionType == QuestionTypes.Numerical).MarksNegative);
            Assert.Equal(24m, _saved.TotalMarks);
        }
    }

    [Fact]
    public async Task A_loaded_test_shows_the_marks_of_each_section()
    {
        _savedRules =
        [
            new SectionRuleRecord { SectionId = PhysicsSectionId, QuestionType = QuestionTypes.Passage, MarksCorrect = 3, MarksNegative = 1 },
            new SectionRuleRecord { SectionId = PhysicsSectionId, QuestionType = QuestionTypes.Single, MarksCorrect = 3, MarksNegative = 1 },
            new SectionRuleRecord
            {
                SectionId = ChemistrySectionId, QuestionType = QuestionTypes.Multiple, MarksCorrect = 4, MarksNegative = 2, PartialMarking = true, PartialMarksPerOption = 1,
            },
        ];

        var detail = (await _service.GetAsync(TestId, CancellationToken.None)).Value;

        Assert.Equal(Line(QuestionTypes.Single, 3, -1), Assert.Single(detail.Sections[0].Marking!));
        Assert.Equal(Line(QuestionTypes.Multiple, 4, -2, 1), Assert.Single(detail.Sections[1].Marking!));
        Assert.Null(detail.Sections[2].Marking);
    }

    [Fact]
    public async Task A_question_added_from_the_bank_goes_to_the_section_for_its_type()
    {
        _savedSections =
        [
            new TestSectionRecord { Id = PhysicsSectionId, Name = "Physics · Section 1", SubjectName = "Physics", DisplayOrder = 1, QuestionCount = 6 },
            new TestSectionRecord { Id = ChemistrySectionId, Name = "Physics · Section 2", SubjectName = "Physics", DisplayOrder = 2, QuestionCount = 8 },
        ];
        _savedRules =
        [
            new SectionRuleRecord { SectionId = PhysicsSectionId, QuestionType = QuestionTypes.Multiple, MarksCorrect = 4, MarksNegative = 2 },
            new SectionRuleRecord { SectionId = ChemistrySectionId, QuestionType = QuestionTypes.Numerical, MarksCorrect = 3, MarksNegative = 0 },
        ];
        var ids = new[] { InBank("Physics", QuestionTypes.Numerical), InBank("Physics", QuestionTypes.Multiple), InBank("Physics", QuestionTypes.Single) };

        var result = await _service.AddQuestionsAsync(TestId, new AddQuestionsToTestRequest { QuestionIds = ids }, CancellationToken.None);

        Assert.Equal(2, result.Value.Added);
        Assert.Equal(1, result.Value.NoMatchingSection);
        Assert.Equal(new[] { ChemistrySectionId, PhysicsSectionId }, _addedTo);
    }

    [Fact]
    public void Marking_lines_are_checked()
    {
        var validator = new BuilderSectionValidator();
        bool Valid(params SectionMarkingDto[] lines) =>
            validator.Validate(new BuilderSectionDto { Id = "a", Name = "Physics", Subject = "Physics", QuestionCount = 5, Marking = lines }).IsValid;

        Assert.True(Valid(Line("multiple", 4, -2, 1), Line("numerical", 3, 0)));
        Assert.False(Valid(Line("single", 4, -1), Line("single", 3, -1)));
        Assert.False(Valid(Line("essay", 4, -1)));
        Assert.False(Valid(Line("single", 0, 0)));
        Assert.False(Valid(Line("single", 4, 1)));
        Assert.False(Valid(Line("single", 4, -1, 1)));
        Assert.False(Valid(Line("multiple", 4, -2, 4)));
    }
}
