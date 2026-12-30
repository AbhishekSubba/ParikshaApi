using System.Text.Json;
using Pariksha.Application.Attempts;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Results;
using Pariksha.Application.Validators;
using Pariksha.Domain.Attempts;
using Pariksha.Domain.Results;

namespace Pariksha.Application.Tests;

/// <summary>Other accepted answers and dropped questions: what may be sent, and what a student sees and when.</summary>
public sealed class PastPaperKeyTests
{
    private static readonly Guid Question = Guid.Parse("00000000-0000-7000-8000-000000000301");

    private static AlternateAnswerDto Keys(params string[] keys) => new() { Keys = keys };

    private static AlternateAnswerDto Number(double value, double tolerance = 0) => new() { Numeric = new NumericAnswerDto { Value = value, Tolerance = tolerance } };

    private static ReviewQuestionDto Review(bool showAnswers, bool shuffle = false, string type = "single")
    {
        var summary = new ResultSummaryRecord { ShowAnswersAfterTest = showAnswers, ShuffleOptions = shuffle, PaperSeed = 7 };
        var row = new ResultReviewRow
        {
            QuestionId = Question, Type = type, MarksToAll = true, SolutionHtml = "<p>why</p>", NumericAnswer = type == "numerical" ? 1 : null,
            AlternateAnswers = type == "numerical" ? """[{"answer":3.14,"tolerance":0.01}]""" : """[{"keys":["D"]}]""",
            Options = """[{"key":"A","html":"one","correct":false},{"key":"B","html":"two","correct":true},{"key":"C","html":"three","correct":false},{"key":"D","html":"four","correct":false}]""",
        };
        return Assert.Single(ResultReportBuilder.BuildQuestions(summary, [], [row], []));
    }

    [Fact]
    public void The_review_shows_the_other_accepted_answers_in_the_letters_the_student_saw()
    {
        var plain = Review(showAnswers: true);
        Assert.Equal(["B"], plain.CorrectKeys);
        Assert.Equal(["D"], Assert.Single(plain.AlternateAnswers!).Keys!);
        Assert.True(plain.MarksToAll);

        var shuffled = Review(showAnswers: true, shuffle: true);
        var letter = Assert.Single(Assert.Single(shuffled.AlternateAnswers!).Keys!);
        Assert.Equal("four", shuffled.Options.Single(option => option.Key == letter).Text.Html);

        Assert.Equal(3.14, Assert.Single(Review(showAnswers: true, type: "numerical").AlternateAnswers!).Numeric!.Value);
    }

    [Fact]
    public void A_test_that_hides_its_answers_hides_these_too()
    {
        foreach (var type in new[] { "single", "numerical" })
        {
            var hidden = Review(showAnswers: false, type: type);

            Assert.Null(hidden.AlternateAnswers);
            Assert.False(hidden.MarksToAll);
            Assert.DoesNotContain("alternateAnswers", JsonSerializer.Serialize(hidden, JsonSerializerOptions.Web));
        }
    }

    [Fact]
    public void Nothing_a_student_gets_during_a_test_has_a_place_for_the_key()
    {
        foreach (var type in new[] { typeof(PaperRow), typeof(AttemptQuestionDto), typeof(AttemptSectionDto), typeof(AttemptSessionDto), typeof(TestBriefDto), typeof(BriefSectionDto) })
        {
            Assert.DoesNotContain(type.GetProperties(), property => property.Name is "AlternateAnswers" or "MarksToAll" or "CorrectKeys" or "NumericAnswer");
        }
    }

    [Fact]
    public void A_saved_question_names_every_accepted_answer()
    {
        Assert.Equal("two or four", StudentHomeBuilder.CorrectAnswerText(new StudentBookmarkRecord
        {
            CorrectOptions = """[{"key":"B","html":"<p>two</p>"}]""", AlternateAnswers = """[{"html":["<p>four</p>"]}]""",
        }));
        Assert.Equal("0.5 or 3.14", StudentHomeBuilder.CorrectAnswerText(new StudentBookmarkRecord { NumericAnswer = 0.5, AlternateAnswers = """[{"answer":3.14,"tolerance":0.01}]""" }));
        Assert.Equal("0.5", StudentHomeBuilder.CorrectAnswerText(new StudentBookmarkRecord { NumericAnswer = 0.5 }));
    }

    [Fact]
    public void The_paper_says_how_many_answers_count_in_a_section()
    {
        PaperRow Row(int number, int? limit) => new()
        {
            SectionId = Question, SectionName = "Physics · Section 2", DisplayOrder = number, QuestionId = Guid.CreateVersion7(), Type = "numerical", MaxAttemptQuestions = limit,
        };
        AttemptSectionDto SectionOf(params PaperRow[] rows) => Assert.Single(AttemptSessionBuilder.Build(new AttemptRecord(), rows, [], DateTimeOffset.UnixEpoch).Sections);

        Assert.Equal(2, SectionOf(Row(1, 2), Row(2, 2), Row(3, 2)).MaxAttemptQuestions);
        Assert.Null(SectionOf(Row(1, 2), Row(2, 2)).MaxAttemptQuestions);
        Assert.Null(SectionOf(Row(1, null)).MaxAttemptQuestions);
    }

    [Fact]
    public void The_question_editor_accepts_only_answers_that_fit_the_question()
    {
        var validator = new QuestionInputValidator();
        bool Valid(QuestionInputDto question, params AlternateAnswerDto[] answers) => validator.Validate(question with { AlternateAnswers = answers }).IsValid;
        var single = ContentTestData.ValidSingle();
        var multiple = single with { Type = "multiple", CorrectKeys = ["A", "C"] };
        var numerical = single with { Type = "numerical", Options = [], CorrectKeys = [], NumericAnswer = new NumericAnswerDto { Value = 0.5 } };

        Assert.True(Valid(single));
        Assert.True(Valid(single, Keys("D")));
        Assert.True(Valid(multiple, Keys("A", "B", "C"), Keys("A")));
        Assert.True(Valid(numerical, Number(3.14, 0.01)));

        Assert.False(Valid(single, Keys("A", "D")));
        Assert.False(Valid(single, Keys("B")));
        Assert.False(Valid(single, Keys("E")));
        Assert.False(Valid(single, Keys()));
        Assert.False(Valid(single, Number(3)));
        Assert.False(Valid(multiple, Keys("C", "A")));
        Assert.False(Valid(multiple, Keys("A", "A")));
        Assert.False(Valid(numerical, Number(0.5)));
        Assert.False(Valid(numerical, Number(1, -1)));
        Assert.False(Valid(numerical, Keys("A")));
        Assert.False(Valid(single, Keys("A"), Keys("C"), Keys("D"), Keys("A"), Keys("C"), Keys("D")));
    }

    [Fact]
    public void The_same_answers_are_always_stored_in_the_same_order()
    {
        AlternateAnswerDto[] one = [Keys("C", "A"), Keys("B"), Keys("B")];
        AlternateAnswerDto[] other = [Keys("B"), Keys("A", "C")];

        Assert.Equal("""[{"keys":["A","C"]},{"keys":["B"]}]""", Domain.Content.AlternateAnswers.ToJson(one.ToAlternates()!));
        Assert.Equal(Domain.Content.AlternateAnswers.ToJson(one.ToAlternates()!), Domain.Content.AlternateAnswers.ToJson(other.ToAlternates()!));
    }

    [Fact]
    public void A_correction_may_change_only_the_other_answers_or_drop_the_question()
    {
        var validator = new CorrectKeyRequestValidator();
        bool Valid(CorrectKeyRequest request) => validator.Validate(request with { Reason = "The official key says so" }).IsValid;

        Assert.True(Valid(new() { MarksToAll = true }));
        Assert.True(Valid(new() { AlternateAnswers = [Keys("D")] }));
        Assert.True(Valid(new() { AlternateAnswers = [] }));
        Assert.True(Valid(new() { CorrectKeys = ["B"], AlternateAnswers = [Keys("D")], MarksToAll = false }));
        Assert.True(Valid(new() { NumericAnswer = 1, AlternateAnswers = [Number(2)] }));

        Assert.False(Valid(new()));
        Assert.False(Valid(new() { CorrectKeys = ["B"], NumericAnswer = 1, MarksToAll = true }));
        Assert.False(Valid(new() { CorrectKeys = ["B"], AlternateAnswers = [Keys("B")] }));
        Assert.False(Valid(new() { AlternateAnswers = [new AlternateAnswerDto()] }));
        Assert.False(Valid(new() { AlternateAnswers = [Keys("Z")] }));
        Assert.False(Valid(new() { AlternateAnswers = [Keys("A") with { Numeric = new NumericAnswerDto() }] }));
        Assert.False(Valid(new() { NumericTolerance = 1, MarksToAll = true }));
    }
}
