using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Content;
using Pariksha.Domain.Identity;
using static Pariksha.Application.Tests.ContentTestData;

namespace Pariksha.Application.Tests;

public sealed class QuestionServiceTests
{
    private sealed record CreateCall(Guid Id, QuestionWrite Write, Guid? CopiedFromId, Guid? SupersedesId);

    private sealed record UpdateCall(Guid Id, QuestionWrite Write);

    private readonly IQuestionRepository _questions = Substitute.For<IQuestionRepository>();
    private readonly ITaxonomyRepository _taxonomy = Substitute.For<ITaxonomyRepository>();
    private readonly ISubjectAccess _subjectAccess = Substitute.For<ISubjectAccess>();
    private readonly IRichTextSanitizer _sanitizer = Substitute.For<IRichTextSanitizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly List<CreateCall> _creates = [];
    private readonly List<UpdateCall> _updates = [];
    private readonly QuestionService _service;

    public QuestionServiceTests()
    {
        SignedInAs(TestData.AdminId, TestData.TenantId);

        // No limit on subjects, unless a test says otherwise.
        _subjectAccess.GetAllowedAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>?>(null));

        // The sanitizer keeps what it is given.
        _sanitizer.Sanitize(Arg.Any<string?>()).Returns(call => call.ArgAt<string?>(0) ?? string.Empty);

        // Physics and Mathematics exist. A topic that is not listed does not.
        _taxonomy.ResolveAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<ResolvedTaxonomy?>(ResolveByName(call.ArgAt<string>(2), call.ArgAt<string>(3))));
        _taxonomy.ListAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<TaxonomyRow>>(TaxonomyRows));

        // Saving works, and remembers what it was asked to save.
        _questions.CreateAsync(
                Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<QuestionWrite>(), Arg.Any<Guid>(),
                Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _creates.Add(new CreateCall(call.ArgAt<Guid>(2), call.ArgAt<QuestionWrite>(3), call.ArgAt<Guid?>(5), call.ArgAt<Guid?>(6)));
                return Task.FromResult(Result.Success());
            });
        _questions.UpdateAsync(
                Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<QuestionWrite>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _updates.Add(new UpdateCall(call.ArgAt<Guid>(2), call.ArgAt<QuestionWrite>(3)));
                return Task.FromResult(Result.Success());
            });

        // A saved question can be loaded by its id, and it is not used by any test.
        _questions.GetAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<QuestionRecord?>(SavedSingle(call.ArgAt<Guid>(1))));
        _questions.GetUsageAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<QuestionUsage?>(new QuestionUsage { UsedInTests = 0, IsLocked = false }));

        _service = new QuestionService(
            _questions,
            _taxonomy,
            _subjectAccess,
            _sanitizer,
            _currentUser,
            new SaveQuestionRequestValidator(),
            new QuestionInputValidator(),
            new BulkQuestionRequestValidator(),
            new QuestionQueryValidator());
    }

    private static ResolvedTaxonomy? ResolveByName(string subject, string topic) => (subject, topic) switch
    {
        ("Physics", "Laws of Motion") => Resolved(),
        ("Physics", _) => new ResolvedTaxonomy { SubjectId = PhysicsId, SubjectName = "Physics" },
        ("Mathematics", "Quadratic Equations") => new ResolvedTaxonomy { SubjectId = MathsId, SubjectName = "Mathematics", TopicId = QuadraticId, TopicName = "Quadratic Equations" },
        ("Mathematics", _) => new ResolvedTaxonomy { SubjectId = MathsId, SubjectName = "Mathematics" },
        _ => null,
    };

    private void SignedInAs(Guid userId, Guid? tenantId)
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.UserId.Returns(userId);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Role.Returns(Roles.Admin);
    }

    private void LimitedTo(params Guid[] subjects) =>
        _subjectAccess.GetAllowedAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>?>(new HashSet<Guid>(subjects)));

    private void UsedByAttempts() =>
        _questions.GetUsageAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<QuestionUsage?>(new QuestionUsage { UsedInTests = 3, IsLocked = true }));

    private void SubjectsOfQuestionsAre(params Guid[] subjects) =>
        _questions.GetSubjectIdsAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>(subjects));

    private static void AssertInvalid(Result result, string field)
    {
        Assert.True(result.IsFailure);
        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.True(
            result.Error.Details!.ContainsKey(field),
            $"Expected a problem with \"{field}\" but the details were: {string.Join(", ", result.Error.Details.Keys)}");
    }

    private static QuestionSummary Summary() => new()
    {
        Id = Guid.CreateVersion7(),
        QuestionNo = 10482,
        StemPreview = "A block of mass 2 kg is pulled with a force of 10 N.",
        Family = "jee",
        SubjectName = "Physics",
        TopicName = "Laws of Motion",
        Type = "single",
        Difficulty = "medium",
        MarksCorrect = 4,
        MarksLost = 1,
        UsedInTests = 0,
        UpdatedOn = new DateOnly(2026, 12, 4),
        Status = "published",
        TotalCount = 1,
    };

    // ---- Create ----

    [Fact]
    public async Task A_published_question_is_cleaned_worked_out_and_saved()
    {
        var result = await _service.CreateAsync(Save(), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        var created = Assert.Single(_creates);
        Assert.Null(created.CopiedFromId);
        Assert.Null(created.SupersedesId);

        var write = created.Write;
        Assert.Equal("jee", write.Family);
        Assert.Equal(PhysicsId, write.SubjectId);
        Assert.Equal(MotionId, write.TopicId);
        Assert.Equal("published", write.Status);
        Assert.Equal("A block of mass 2 kg is pulled with a force of 10 N.", write.StemText);
        Assert.Equal(64, write.StemHash.Length);
        Assert.Equal(4m, write.Marks);
        Assert.Equal(1m, write.Negative); // The editor sends -1. The database keeps the 1 that is lost.
        Assert.Equal(new[] { "A", "B", "C", "D" }, write.Options.Select(option => option.Key).ToArray());
        Assert.Equal(new[] { 1, 2, 3, 4 }, write.Options.Select(option => option.Order).ToArray());
        Assert.Equal(new[] { "B" }, write.Options.Where(option => option.Correct).Select(option => option.Key).ToArray());
        Assert.Null(write.NumericAnswer);
        Assert.Null(write.Passage);

        // The answer is the saved question, loaded again, with the code teachers read out.
        Assert.Equal(created.Id, result.Value.Id);
        Assert.Equal("Q-10482", result.Value.Code);
        Assert.Null(result.Value.Replaces);
    }

    [Fact]
    public async Task Every_piece_of_rich_text_goes_through_the_sanitizer()
    {
        _sanitizer.Sanitize(Arg.Any<string?>()).Returns(call => $"clean:{call.ArgAt<string?>(0)}");

        var result = await _service.CreateAsync(Save(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var write = Assert.Single(_creates).Write;
        Assert.StartsWith("clean:", write.StemHtml);
        Assert.StartsWith("clean:", write.SolutionHtml);
        Assert.All(write.Options, option => Assert.StartsWith("clean:", option.Html));
    }

    [Fact]
    public async Task A_draft_may_be_saved_unfinished()
    {
        var unfinished = ValidSingle() with
        {
            Stem = new RichTextDto(),
            Solution = new RichTextDto(),
            CorrectKeys = [],
        };

        var result = await _service.CreateAsync(Save(unfinished, "draft"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var write = Assert.Single(_creates).Write;
        Assert.Equal("draft", write.Status);
        Assert.DoesNotContain(write.Options, option => option.Correct);
    }

    [Fact]
    public async Task A_published_question_that_is_not_finished_says_what_is_missing()
    {
        var unfinished = ValidSingle() with { Solution = new RichTextDto(), CorrectKeys = [] };

        var result = await _service.CreateAsync(Save(unfinished), CancellationToken.None);

        Assert.Equal("QUESTION_INCOMPLETE", result.Error.Code);
        Assert.Equal(new[] { "answer", "solution" }, result.Error.Details!["question"]);
        await _questions.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default, default!, default, default, default, default);
    }

    [Fact]
    public async Task A_numerical_question_keeps_its_answer_and_tolerance_and_drops_any_options()
    {
        var numerical = ValidSingle() with
        {
            Type = "numerical",
            CorrectKeys = [],
            NumericAnswer = new NumericAnswerDto { Value = 12.5, Tolerance = 0.5 },
            Marking = new MarkingSchemeDto { Correct = 4, Wrong = 0 },
        };

        var result = await _service.CreateAsync(Save(numerical), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        var write = Assert.Single(_creates).Write;
        Assert.Equal(12.5, write.NumericAnswer);
        Assert.Equal(0.5, write.NumericTolerance);
        Assert.Empty(write.Options);
        Assert.Equal(0m, write.Negative);
    }

    [Fact]
    public async Task A_published_numerical_question_needs_its_answer()
    {
        var numerical = ValidSingle() with { Type = "numerical", CorrectKeys = [], NumericAnswer = null };

        var result = await _service.CreateAsync(Save(numerical), CancellationToken.None);

        Assert.Equal("QUESTION_INCOMPLETE", result.Error.Code);
        Assert.Contains("numeric", result.Error.Details!["question"]);
    }

    [Fact]
    public async Task A_passage_question_keeps_its_passage()
    {
        var passage = ValidSingle() with
        {
            Type = "passage",
            Passage = new PassageDraftDto { Title = "Read the passage", Body = new RichTextDto { Html = "<p>A long passage.</p>" } },
        };

        var result = await _service.CreateAsync(Save(passage), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        var saved = Assert.Single(_creates).Write.Passage;
        Assert.NotNull(saved);
        Assert.Equal("Read the passage", saved.Title);
        Assert.Equal("<p>A long passage.</p>", saved.BodyHtml);
    }

    [Fact]
    public async Task A_published_passage_question_needs_the_passage_itself()
    {
        var passage = ValidSingle() with { Type = "passage", Passage = null };

        var result = await _service.CreateAsync(Save(passage), CancellationToken.None);

        Assert.Equal("QUESTION_INCOMPLETE", result.Error.Code);
        Assert.Contains("passage", result.Error.Details!["question"]);
    }

    [Fact]
    public async Task A_subject_that_does_not_exist_is_a_problem_with_the_subject()
    {
        var result = await _service.CreateAsync(Save(ValidSingle() with { Subject = "Physiks" }), CancellationToken.None);

        AssertInvalid(result, "subject");
        Assert.Empty(_creates);
    }

    [Fact]
    public async Task A_topic_that_does_not_exist_is_a_problem_with_the_topic()
    {
        var result = await _service.CreateAsync(Save(ValidSingle() with { Topic = "Magic" }), CancellationToken.None);

        AssertInvalid(result, "topic");
        Assert.Empty(_creates);
    }

    [Fact]
    public async Task Names_are_trimmed_before_they_are_looked_up()
    {
        var result = await _service.CreateAsync(Save(ValidSingle() with { Subject = "  Physics ", Topic = " Laws of Motion  " }), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
    }

    [Fact]
    public async Task A_teacher_may_add_questions_in_their_own_subjects()
    {
        LimitedTo(PhysicsId);

        var result = await _service.CreateAsync(Save(), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task A_teacher_may_not_add_questions_in_another_subject()
    {
        LimitedTo(MathsId);

        var result = await _service.CreateAsync(Save(), CancellationToken.None);

        Assert.Equal("SUBJECT_NOT_ALLOWED", result.Error.Code);
        Assert.Empty(_creates);
    }

    [Fact]
    public async Task Creating_needs_an_institute()
    {
        SignedInAs(TestData.AdminId, null);

        var result = await _service.CreateAsync(Save(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task A_request_without_a_question_is_refused()
    {
        var result = await _service.CreateAsync(new SaveQuestionRequest { Question = null, Status = "draft" }, CancellationToken.None);

        AssertInvalid(result, "question");
    }

    [Fact]
    public async Task The_status_must_be_draft_or_published()
    {
        var result = await _service.CreateAsync(Save(status: "archived"), CancellationToken.None);

        AssertInvalid(result, "status");
    }

    [Fact]
    public async Task An_unknown_exam_is_refused()
    {
        var result = await _service.CreateAsync(Save(ValidSingle() with { Exam = "cat" }), CancellationToken.None);

        AssertInvalid(result, "exam");
    }

    [Fact]
    public async Task Marks_outside_the_allowed_range_are_refused()
    {
        var result = await _service.CreateAsync(Save(ValidSingle() with { Marking = new MarkingSchemeDto { Correct = 0, Wrong = -1 } }), CancellationToken.None);

        AssertInvalid(result, "marking.correct");
    }

    [Fact]
    public async Task A_single_answer_question_cannot_have_two_correct_options()
    {
        var result = await _service.CreateAsync(Save(ValidSingle() with { CorrectKeys = ["A", "B"] }), CancellationToken.None);

        AssertInvalid(result, "correctKeys");
    }

    [Fact]
    public async Task Options_must_be_a_b_c_and_d()
    {
        var question = ValidSingle() with { Options = ValidSingle().Options.Take(3).ToList() };

        var result = await _service.CreateAsync(Save(question), CancellationToken.None);

        AssertInvalid(result, "options");
    }

    [Fact]
    public async Task A_picture_needs_an_https_link_and_a_description()
    {
        var question = ValidSingle() with { Figure = new QuestionFigureDto { Src = "http://example.in/a.png", Alt = "" } };

        var result = await _service.CreateAsync(Save(question), CancellationToken.None);

        AssertInvalid(result, "figure.src");
        Assert.True(result.Error.Details!.ContainsKey("figure.alt"));
    }

    [Fact]
    public async Task A_request_with_parts_left_out_is_handled_without_a_crash()
    {
        // JSON can send null where the type says there is always a value.
        var question = new QuestionInputDto
        {
            Exam = "jee",
            Subject = "Physics",
            Topic = "Laws of Motion",
            Type = "single",
            Difficulty = "easy",
            Stem = null!,
            Options = null!,
            CorrectKeys = null!,
            Solution = null!,
            Marking = null!,
        };

        var result = await _service.CreateAsync(Save(question, "draft"), CancellationToken.None);

        AssertInvalid(result, "options");
    }

    // ---- Update ----

    [Fact]
    public async Task Changing_the_answer_of_an_unused_question_saves_it_in_place()
    {
        var id = Guid.CreateVersion7();

        var result = await _service.UpdateAsync(id, Save(ValidSingle() with { CorrectKeys = ["C"] }), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        var update = Assert.Single(_updates);
        Assert.Equal(id, update.Id);
        Assert.Equal(new[] { "C" }, update.Write.Options.Where(option => option.Correct).Select(option => option.Key).ToArray());
        Assert.Empty(_creates);
        Assert.Equal(id, result.Value.Id);
        Assert.Null(result.Value.Replaces);
    }

    private Guid SavedWithOtherAnswers()
    {
        var id = Guid.CreateVersion7();
        _questions.GetAsync(Arg.Any<Guid>(), id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<QuestionRecord?>(new QuestionRecord
        {
            Id = id, Family = "jee", SubjectName = "Physics", TopicName = "Laws of Motion", Type = "single", Difficulty = "medium", MarksCorrect = 4, MarksLost = 1,
            Status = "published", Options = SavedSingle().Options, AlternateAnswers = """[{"keys":["D"]}]""", MarksToAll = true,
        }));
        return id;
    }

    [Fact]
    public async Task An_edit_that_does_not_mention_the_other_accepted_answers_keeps_them()
    {
        var id = SavedWithOtherAnswers();

        await _service.UpdateAsync(id, Save(), CancellationToken.None);
        await _service.UpdateAsync(id, Save(ValidSingle() with { AlternateAnswers = [], MarksToAll = false }), CancellationToken.None);

        Assert.Equal("D", Assert.Single(_updates[0].Write.Alternates!).Canonical);
        Assert.True(_updates[0].Write.MarksToAll);
        Assert.Empty(_updates[1].Write.Alternates!);
        Assert.False(_updates[1].Write.MarksToAll);
    }

    [Fact]
    public async Task The_editor_gets_the_other_accepted_answers()
    {
        var detail = (await _service.GetAsync(SavedWithOtherAnswers(), CancellationToken.None)).Value;

        Assert.Equal(new[] { "D" }, Assert.Single(detail.AlternateAnswers).Keys);
        Assert.True(detail.MarksToAll);
    }

    [Fact]
    public async Task The_editor_is_told_when_students_have_answered_the_question()
    {
        var id = SavedWithOtherAnswers();
        Assert.False((await _service.GetAsync(id, CancellationToken.None)).Value.Answered);

        UsedByAttempts();
        Assert.True((await _service.GetAsync(id, CancellationToken.None)).Value.Answered);
    }

    [Fact]
    public async Task Another_accepted_answer_on_an_attempted_question_makes_a_new_question()
    {
        UsedByAttempts();

        await _service.UpdateAsync(Guid.CreateVersion7(), Save(ValidSingle() with { AlternateAnswers = [new AlternateAnswerDto { Keys = ["C"] }] }), CancellationToken.None);

        Assert.Equal("C", Assert.Single(Assert.Single(_creates).Write.Alternates!).Canonical);
        Assert.Empty(_updates);
    }

    [Fact]
    public async Task Changing_the_answer_of_a_question_students_have_attempted_makes_a_new_question()
    {
        UsedByAttempts();
        var id = Guid.CreateVersion7();

        var result = await _service.UpdateAsync(id, Save(ValidSingle() with { CorrectKeys = ["C"] }), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        var created = Assert.Single(_creates);
        Assert.NotEqual(id, created.Id);
        Assert.Equal(id, created.CopiedFromId);
        Assert.Equal(id, created.SupersedesId);
        Assert.Empty(_updates);

        // The editor is sent to the new question and told which one it replaces.
        Assert.Equal(created.Id, result.Value.Id);
        Assert.Equal(id, result.Value.Replaces);
    }

    [Fact]
    public async Task Changing_the_marks_of_a_question_students_have_attempted_also_makes_a_new_question()
    {
        UsedByAttempts();
        var id = Guid.CreateVersion7();
        var question = ValidSingle() with { Marking = new MarkingSchemeDto { Correct = 5, Wrong = -1 } };

        var result = await _service.UpdateAsync(id, Save(question), CancellationToken.None);

        Assert.Equal(id, result.Value.Replaces);
        Assert.Single(_creates);
        Assert.Empty(_updates);
    }

    [Fact]
    public async Task Fixing_the_wording_of_a_question_students_have_attempted_keeps_it_in_place()
    {
        UsedByAttempts();
        var id = Guid.CreateVersion7();
        var question = ValidSingle() with { Stem = new RichTextDto { Html = "<p>A block of mass 2 kg is pulled by a 10 N force.</p>" } };

        var result = await _service.UpdateAsync(id, Save(question), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Equal(id, Assert.Single(_updates).Id);
        Assert.Empty(_creates);
        Assert.Null(result.Value.Replaces);
    }

    [Fact]
    public async Task The_order_in_which_correct_options_are_listed_is_not_a_change_of_the_answer()
    {
        // The saved question has B correct. Sending it with the same key must not look like a new answer.
        UsedByAttempts();
        var id = Guid.CreateVersion7();

        var result = await _service.UpdateAsync(id, Save(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(_updates);
        Assert.Empty(_creates);
    }

    [Fact]
    public async Task Updating_a_question_that_does_not_exist_is_not_found()
    {
        var id = Guid.CreateVersion7();
        _questions.GetAsync(TestData.TenantId, id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<QuestionRecord?>(null));

        var result = await _service.UpdateAsync(id, Save(), CancellationToken.None);

        Assert.Equal("QUESTION_NOT_FOUND", result.Error.Code);
        Assert.Empty(_updates);
    }

    [Fact]
    public async Task An_invalid_update_is_refused_before_anything_is_read()
    {
        var result = await _service.UpdateAsync(Guid.CreateVersion7(), Save(ValidSingle() with { Difficulty = "impossible" }), CancellationToken.None);

        AssertInvalid(result, "difficulty");
        await _questions.DidNotReceiveWithAnyArgs().GetAsync(default, default, default);
    }

    [Fact]
    public async Task A_teacher_cannot_change_a_question_in_another_subject()
    {
        LimitedTo(PhysicsId);
        SubjectsOfQuestionsAre(MathsId);

        var result = await _service.UpdateAsync(Guid.CreateVersion7(), Save(), CancellationToken.None);

        Assert.Equal("SUBJECT_NOT_ALLOWED", result.Error.Code);
        Assert.Empty(_updates);
    }

    [Fact]
    public async Task A_teacher_cannot_move_a_question_into_another_subject()
    {
        LimitedTo(PhysicsId);
        SubjectsOfQuestionsAre(PhysicsId);
        var toMaths = ValidSingle() with { Subject = "Mathematics", Topic = "Quadratic Equations" };

        var result = await _service.UpdateAsync(Guid.CreateVersion7(), Save(toMaths), CancellationToken.None);

        Assert.Equal("SUBJECT_NOT_ALLOWED", result.Error.Code);
        Assert.Empty(_updates);
    }

    [Fact]
    public async Task A_teacher_may_change_a_question_in_their_own_subject()
    {
        LimitedTo(PhysicsId);
        SubjectsOfQuestionsAre(PhysicsId);

        var result = await _service.UpdateAsync(Guid.CreateVersion7(), Save(), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task A_refusal_from_the_database_is_passed_on()
    {
        _questions.UpdateAsync(
                Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<QuestionWrite>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result>(Errors.QuestionLocked));

        var result = await _service.UpdateAsync(Guid.CreateVersion7(), Save(), CancellationToken.None);

        Assert.Equal("QUESTION_LOCKED", result.Error.Code);
    }

    // ---- Bulk ----

    private static BulkQuestionRequest Bulk(string action, params Guid[] ids) => new() { Ids = ids, Action = action };

    [Fact]
    public async Task Archiving_counts_each_question_once()
    {
        var a = Guid.CreateVersion7();
        var b = Guid.CreateVersion7();
        _questions.ArchiveAsync(TestData.TenantId, TestData.AdminId, Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2), Arg.Any<CancellationToken>())
            .Returns(2);

        var result = await _service.BulkAsync(Bulk("archive", a, a, b), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Equal(2, result.Value.Affected);
    }

    [Fact]
    public async Task Duplicating_gives_each_copy_its_own_new_id()
    {
        IReadOnlyList<Guid>? newIds = null;
        _questions.DuplicateAsync(
                TestData.TenantId, TestData.AdminId, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                newIds = call.ArgAt<IReadOnlyList<Guid>>(3);
                return Task.FromResult(call.ArgAt<IReadOnlyList<Guid>>(2).Count);
            });
        var ids = new[] { Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7() };

        var result = await _service.BulkAsync(Bulk("duplicate", ids), CancellationToken.None);

        Assert.Equal(3, result.Value.Affected);
        Assert.NotNull(newIds);
        Assert.Equal(3, newIds.Distinct().Count());
        Assert.Empty(newIds.Intersect(ids));
    }

    [Fact]
    public async Task Moving_questions_trims_the_names_it_sends()
    {
        _questions.ChangeTopicAsync(
                TestData.TenantId, TestData.AdminId, Arg.Any<IReadOnlyCollection<Guid>>(), "Physics", "Gravitation", Arg.Any<CancellationToken>())
            .Returns(1);
        var request = Bulk("change-topic", Guid.CreateVersion7()) with { Subject = " Physics ", Topic = " Gravitation " };

        var result = await _service.BulkAsync(request, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Equal(1, result.Value.Affected);
    }

    [Fact]
    public async Task A_bulk_request_with_no_questions_is_refused()
    {
        var result = await _service.BulkAsync(Bulk("archive"), CancellationToken.None);

        AssertInvalid(result, "ids");
    }

    [Fact]
    public async Task A_bulk_request_for_too_many_questions_is_refused()
    {
        var ids = Enumerable.Range(0, QuestionLimits.MaxBulkIds + 1).Select(_ => Guid.CreateVersion7()).ToArray();

        var result = await _service.BulkAsync(Bulk("archive", ids), CancellationToken.None);

        AssertInvalid(result, "ids");
    }

    [Fact]
    public async Task An_unknown_bulk_action_is_refused()
    {
        var result = await _service.BulkAsync(Bulk("delete", Guid.CreateVersion7()), CancellationToken.None);

        AssertInvalid(result, "action");
    }

    [Fact]
    public async Task Moving_questions_needs_a_subject_and_a_topic()
    {
        var result = await _service.BulkAsync(Bulk("change-topic", Guid.CreateVersion7()), CancellationToken.None);

        AssertInvalid(result, "subject");
        Assert.True(result.Error.Details!.ContainsKey("topic"));
    }

    [Fact]
    public async Task A_teacher_cannot_archive_questions_in_another_subject()
    {
        LimitedTo(PhysicsId);
        SubjectsOfQuestionsAre(PhysicsId, MathsId);

        var result = await _service.BulkAsync(Bulk("archive", Guid.CreateVersion7(), Guid.CreateVersion7()), CancellationToken.None);

        Assert.Equal("SUBJECT_NOT_ALLOWED", result.Error.Code);
        await _questions.DidNotReceiveWithAnyArgs().ArchiveAsync(default, default, default!, default);
    }

    [Fact]
    public async Task A_teacher_cannot_move_questions_into_a_subject_they_were_not_given()
    {
        LimitedTo(PhysicsId);
        SubjectsOfQuestionsAre(PhysicsId);
        var request = Bulk("change-topic", Guid.CreateVersion7()) with { Subject = "Mathematics", Topic = "Quadratic Equations" };

        var result = await _service.BulkAsync(request, CancellationToken.None);

        Assert.Equal("SUBJECT_NOT_ALLOWED", result.Error.Code);
        await _questions.DidNotReceiveWithAnyArgs().ChangeTopicAsync(default, default, default!, default!, default!, default);
    }

    [Fact]
    public async Task A_teacher_may_move_questions_within_their_own_subject()
    {
        LimitedTo(PhysicsId);
        SubjectsOfQuestionsAre(PhysicsId);
        _questions.ChangeTopicAsync(
                TestData.TenantId, TestData.AdminId, Arg.Any<IReadOnlyCollection<Guid>>(), "Physics", "Gravitation", Arg.Any<CancellationToken>())
            .Returns(1);
        var request = Bulk("change-topic", Guid.CreateVersion7()) with { Subject = "Physics", Topic = "Gravitation" };

        var result = await _service.BulkAsync(request, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
    }

    // ---- List and get ----

    private void TheBankHasOneQuestion(Action<QuestionFilter>? seen = null)
    {
        _questions.ListAsync(TestData.TenantId, Arg.Any<QuestionFilter>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                seen?.Invoke(call.ArgAt<QuestionFilter>(1));
                return Task.FromResult(new QuestionPageResult([Summary()], 1));
            });
        _questions.GetCountsAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new QuestionCounts { Total = 10, Published = 6, Draft = 3, Archived = 1 }));
    }

    [Fact]
    public async Task The_list_starts_at_page_one_with_twenty_questions_and_counts_for_the_whole_bank()
    {
        QuestionFilter? filter = null;
        TheBankHasOneQuestion(seen => filter = seen);

        var result = await _service.ListAsync(new QuestionQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Equal(0, filter!.Offset);
        Assert.Equal(QuestionLimits.DefaultPageSize, filter.Limit);
        Assert.Equal(1, result.Value.Page);
        Assert.Equal(QuestionLimits.DefaultPageSize, result.Value.PageSize);
        Assert.Equal(1, result.Value.Total);

        var item = Assert.Single(result.Value.Items);
        Assert.Equal("Q-10482", item.Code);
        Assert.Equal(-1m, item.Marking.Wrong);
        Assert.Equal(4m, item.Marking.Correct);

        Assert.Equal(10, result.Value.Counts.Total);
        Assert.Equal(6, result.Value.Counts.Published);
        Assert.Equal(3, result.Value.Counts.Draft);
        Assert.Equal(0, result.Value.Counts.InReview);
        Assert.Equal(1, result.Value.Counts.Archived);
    }

    [Fact]
    public async Task A_later_page_skips_the_earlier_ones()
    {
        QuestionFilter? filter = null;
        TheBankHasOneQuestion(seen => filter = seen);

        var result = await _service.ListAsync(new QuestionQuery { Page = 3, PageSize = 10 }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(20, filter!.Offset);
        Assert.Equal(10, filter.Limit);
        Assert.Equal(3, result.Value.Page);
    }

    [Fact]
    public async Task All_and_blank_filters_mean_no_filter_and_the_search_is_trimmed()
    {
        QuestionFilter? filter = null;
        TheBankHasOneQuestion(seen => filter = seen);

        var query = new QuestionQuery { Exam = "all", Status = "all", Type = "", Subject = " Physics ", Search = "  force  " };
        var result = await _service.ListAsync(query, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Null(filter!.Family);
        Assert.Null(filter.Status);
        Assert.Null(filter.Type);
        Assert.Equal("Physics", filter.Subject);
        Assert.Equal("force", filter.Search);
    }

    [Theory]
    [InlineData("exam")]
    [InlineData("page")]
    [InlineData("pageSize")]
    public async Task A_list_query_with_a_bad_value_is_refused(string field)
    {
        var query = field switch
        {
            "exam" => new QuestionQuery { Exam = "cat" },
            "page" => new QuestionQuery { Page = 0 },
            _ => new QuestionQuery { PageSize = QuestionLimits.MaxPageSize + 1 },
        };

        var result = await _service.ListAsync(query, CancellationToken.None);

        AssertInvalid(result, field);
        await _questions.DidNotReceiveWithAnyArgs().ListAsync(default, default!, default);
    }

    [Fact]
    public async Task Listing_needs_an_institute()
    {
        SignedInAs(TestData.AdminId, null);

        var result = await _service.ListAsync(new QuestionQuery(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task A_question_is_loaded_the_way_the_editor_reads_it()
    {
        var id = Guid.CreateVersion7();

        var result = await _service.GetAsync(id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var question = result.Value;
        Assert.Equal(id, question.Id);
        Assert.Equal("Q-10482", question.Code);
        Assert.Equal("jee", question.Exam);
        Assert.Equal(new[] { "B" }, question.CorrectKeys.ToArray());
        Assert.Equal(4, question.Options.Count);
        Assert.Equal(-1m, question.Marking.Wrong);
        Assert.Null(question.NumericAnswer);
        Assert.Null(question.Replaces);
        Assert.Equal("Rajesh Kulkarni", question.CreatedBy);
    }

    [Fact]
    public async Task A_question_that_does_not_exist_is_not_found()
    {
        var id = Guid.CreateVersion7();
        _questions.GetAsync(TestData.TenantId, id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<QuestionRecord?>(null));

        var result = await _service.GetAsync(id, CancellationToken.None);

        Assert.Equal("QUESTION_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task Getting_a_question_needs_an_institute()
    {
        SignedInAs(TestData.AdminId, null);

        var result = await _service.GetAsync(Guid.CreateVersion7(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }
}
