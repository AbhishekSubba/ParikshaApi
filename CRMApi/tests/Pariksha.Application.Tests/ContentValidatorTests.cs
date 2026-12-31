using FluentValidation.Results;
using Pariksha.Application.Dtos;
using Pariksha.Application.Validators;
using Pariksha.Domain.Content;
using static Pariksha.Application.Tests.ContentTestData;

namespace Pariksha.Application.Tests;

public sealed class QuestionInputValidatorTests
{
    private readonly QuestionInputValidator _validator = new();

    private static string[] Problems(ValidationResult result) =>
        result.Errors.Select(error => error.PropertyName).Distinct().ToArray();

    [Fact]
    public void A_complete_single_answer_question_passes()
    {
        Assert.True(_validator.Validate(ValidSingle()).IsValid);
    }

    [Fact]
    public void A_multiple_answer_question_may_have_two_correct_options()
    {
        var question = ValidSingle() with { Type = "multiple", CorrectKeys = ["A", "C"] };

        Assert.True(_validator.Validate(question).IsValid);
    }

    [Fact]
    public void A_multiple_answer_question_may_have_none_while_it_is_a_draft()
    {
        // Whether a published question is complete is the checklist's job, so the shape alone is fine.
        var question = ValidSingle() with { Type = "multiple", CorrectKeys = [] };

        Assert.True(_validator.Validate(question).IsValid);
    }

    [Theory]
    [InlineData("/papers/jee-main-2024-01-30-s2/0123456789abcdef0123456789abcdef.webp", true)]
    [InlineData("https://cdn.example.in/a.png", true)]
    [InlineData("http://cdn.example.in/a.png", false)]
    [InlineData("//evil.example/papers/a/0123456789abcdef0123456789abcdef.webp", false)]
    [InlineData("/papers/../appsettings.json", false)]
    [InlineData("/papers/a/../0123456789abcdef0123456789abcdef.webp", false)]
    [InlineData("/papers/a/0123456789abcdef0123456789abcdef.svg", false)]
    [InlineData("/papers/a/0123456789abcdef0123456789abcdef.webp\n", false)]
    [InlineData("javascript:alert(1)", false)]
    public void A_picture_comes_from_https_or_from_the_papers_the_api_serves(string src, bool allowed)
    {
        var result = _validator.Validate(ValidSingle() with { Figure = new QuestionFigureDto { Src = src, Alt = "The question" } });

        Assert.Equal(allowed, result.IsValid);
    }

    [Fact]
    public void The_same_correct_option_cannot_be_listed_twice()
    {
        var question = ValidSingle() with { Type = "multiple", CorrectKeys = ["A", "A"] };

        Assert.Contains("CorrectKeys", Problems(_validator.Validate(question)));
    }

    [Fact]
    public void A_correct_key_must_be_one_of_the_four_letters()
    {
        var question = ValidSingle() with { CorrectKeys = ["E"] };

        Assert.Contains("CorrectKeys", Problems(_validator.Validate(question)));
    }

    [Fact]
    public void Options_must_be_each_of_a_b_c_and_d_once()
    {
        var twice = ValidSingle().Options.Select(option => option.Key == "D" ? option with { Key = "C" } : option).ToList();

        Assert.Contains("Options", Problems(_validator.Validate(ValidSingle() with { Options = twice })));
    }

    [Fact]
    public void A_numerical_question_does_not_look_at_its_options()
    {
        var question = ValidSingle() with
        {
            Type = "numerical",
            Options = [],
            CorrectKeys = [],
            NumericAnswer = new NumericAnswerDto { Value = 3, Tolerance = 0 },
        };

        Assert.True(_validator.Validate(question).IsValid);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(1e301)]
    public void A_numeric_answer_must_be_a_real_number(double value)
    {
        var question = ValidSingle() with { Type = "numerical", NumericAnswer = new NumericAnswerDto { Value = value, Tolerance = 0 } };

        Assert.Contains("NumericAnswer.Value", Problems(_validator.Validate(question)));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(double.NaN)]
    public void A_tolerance_must_be_zero_or_more(double tolerance)
    {
        var question = ValidSingle() with { Type = "numerical", NumericAnswer = new NumericAnswerDto { Value = 3, Tolerance = tolerance } };

        Assert.Contains("NumericAnswer.Tolerance", Problems(_validator.Validate(question)));
    }

    [Theory]
    [InlineData(0.24)]
    [InlineData(20.01)]
    [InlineData(1.005)]
    public void Marks_for_a_right_answer_are_from_a_quarter_to_twenty_with_two_decimals(double correct)
    {
        var question = ValidSingle() with { Marking = new MarkingSchemeDto { Correct = (decimal)correct, Wrong = 0 } };

        Assert.Contains("Marking.Correct", Problems(_validator.Validate(question)));
    }

    [Theory]
    [InlineData(0.25)]
    [InlineData(4.0)]
    [InlineData(20.0)]
    public void Marks_inside_the_range_are_accepted(double correct)
    {
        var question = ValidSingle() with { Marking = new MarkingSchemeDto { Correct = (decimal)correct, Wrong = -1 } };

        Assert.True(_validator.Validate(question).IsValid);
    }

    [Theory]
    [InlineData(-21.0)]
    [InlineData(21.0)]
    [InlineData(-0.333)]
    public void Marks_lost_are_at_most_twenty_with_two_decimals(double wrong)
    {
        var question = ValidSingle() with { Marking = new MarkingSchemeDto { Correct = 4, Wrong = (decimal)wrong } };

        Assert.Contains("Marking.Wrong", Problems(_validator.Validate(question)));
    }

    [Fact]
    public void A_penalty_written_as_a_positive_number_is_also_accepted()
    {
        // The editor sends a negative number, but a client that sends 1 means the same thing.
        var question = ValidSingle() with { Marking = new MarkingSchemeDto { Correct = 4, Wrong = 1 } };

        Assert.True(_validator.Validate(question).IsValid);
    }

    [Fact]
    public void Rich_text_has_a_length_limit()
    {
        var tooLong = new RichTextDto { Html = new string('a', QuestionLimits.MaxHtmlLength + 1) };

        var result = _validator.Validate(ValidSingle() with { Stem = tooLong, Solution = tooLong });

        Assert.Contains("Stem.Html", Problems(result));
        Assert.Contains("Solution.Html", Problems(result));
    }

    [Fact]
    public void A_picture_link_must_be_https_with_a_host()
    {
        var result = _validator.Validate(ValidSingle() with { Figure = new QuestionFigureDto { Src = "ftp://x.in/a.png", Alt = "A figure" } });

        Assert.Contains("Figure.Src", Problems(result));
    }

    [Fact]
    public void A_picture_with_a_link_and_a_description_passes()
    {
        var result = _validator.Validate(ValidSingle() with { Figure = new QuestionFigureDto { Src = "https://cdn.example.in/a.png", Alt = "A block on a floor", Caption = "Figure 1" } });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void A_picture_caption_has_a_length_limit()
    {
        var figure = new QuestionFigureDto { Src = "https://cdn.example.in/a.png", Alt = "A block", Caption = new string('c', QuestionLimits.MaxFigureTextLength + 1) };

        Assert.Contains("Figure.Caption", Problems(_validator.Validate(ValidSingle() with { Figure = figure })));
    }

    [Fact]
    public void A_passage_has_a_length_limit()
    {
        var passage = new PassageDraftDto { Title = new string('t', 201), Body = new RichTextDto { Html = new string('p', QuestionLimits.MaxHtmlLength + 1) } };

        var result = _validator.Validate(ValidSingle() with { Type = "passage", Passage = passage });

        Assert.Contains("Passage.Title", Problems(result));
        Assert.Contains("Passage.Body.Html", Problems(result));
    }

    [Theory]
    [InlineData("exam")]
    [InlineData("subject")]
    [InlineData("topic")]
    [InlineData("type")]
    [InlineData("difficulty")]
    public void The_words_that_name_a_question_must_be_valid(string field)
    {
        var question = field switch
        {
            "exam" => ValidSingle() with { Exam = "CAT" },
            "subject" => ValidSingle() with { Subject = "" },
            "topic" => ValidSingle() with { Topic = "" },
            "type" => ValidSingle() with { Type = "essay" },
            _ => ValidSingle() with { Difficulty = "extreme" },
        };

        Assert.Contains(char.ToUpperInvariant(field[0]) + field[1..], Problems(_validator.Validate(question)));
    }
}

public sealed class TaxonomyValidatorTests
{
    [Theory]
    [InlineData("jee", "Physics", true)]
    [InlineData("banking", "Quantitative Aptitude", true)]
    [InlineData("jee", "", false)]
    [InlineData("jee", "   ", false)]
    [InlineData("cat", "Physics", false)]
    public void A_subject_needs_an_exam_and_a_name(string exam, string name, bool valid)
    {
        Assert.Equal(valid, new CreateSubjectRequestValidator().Validate(new CreateSubjectRequest(exam, name)).IsValid);
    }

    [Fact]
    public void A_name_of_exactly_eighty_letters_is_fine_and_one_more_is_not()
    {
        var validator = new CreateTopicRequestValidator();

        Assert.True(validator.Validate(new CreateTopicRequest(new string('x', QuestionLimits.MaxNameLength))).IsValid);
        Assert.False(validator.Validate(new CreateTopicRequest(new string('x', QuestionLimits.MaxNameLength + 1))).IsValid);
    }

    [Fact]
    public void Spaces_around_a_name_do_not_count_toward_the_limit()
    {
        var padded = "  " + new string('x', QuestionLimits.MaxNameLength) + "  ";

        Assert.True(new RenameRequestValidator().Validate(new RenameRequest(padded)).IsValid);
    }

    [Fact]
    public void A_null_name_is_refused_without_a_crash()
    {
        Assert.False(new RenameRequestValidator().Validate(new RenameRequest(null!)).IsValid);
    }

    [Fact]
    public void A_teacher_list_may_be_empty()
    {
        Assert.True(new SetTeacherSubjectsRequestValidator().Validate(new SetTeacherSubjectsRequest([])).IsValid);
    }
}

public sealed class BulkAndQueryValidatorTests
{
    [Theory]
    [InlineData("archive")]
    [InlineData("duplicate")]
    public void Archive_and_duplicate_need_only_the_questions(string action)
    {
        var request = new BulkQuestionRequest { Ids = [Guid.CreateVersion7()], Action = action };

        Assert.True(new BulkQuestionRequestValidator().Validate(request).IsValid);
    }

    [Fact]
    public void Moving_needs_a_subject_and_a_topic()
    {
        var validator = new BulkQuestionRequestValidator();
        var ids = new[] { Guid.CreateVersion7() };

        Assert.False(validator.Validate(new BulkQuestionRequest { Ids = ids, Action = "change-topic" }).IsValid);
        Assert.True(validator.Validate(new BulkQuestionRequest { Ids = ids, Action = "change-topic", Subject = "Physics", Topic = "Optics" }).IsValid);
    }

    [Fact]
    public void Five_hundred_questions_are_allowed_and_five_hundred_and_one_are_not()
    {
        var validator = new BulkQuestionRequestValidator();
        var ok = Enumerable.Range(0, QuestionLimits.MaxBulkIds).Select(_ => Guid.CreateVersion7()).ToList();
        var tooMany = ok.Append(Guid.CreateVersion7()).ToList();

        Assert.True(validator.Validate(new BulkQuestionRequest { Ids = ok, Action = "archive" }).IsValid);
        Assert.False(validator.Validate(new BulkQuestionRequest { Ids = tooMany, Action = "archive" }).IsValid);
    }

    [Fact]
    public void An_empty_query_and_the_all_filters_of_the_react_app_pass()
    {
        var validator = new QuestionQueryValidator();

        Assert.True(validator.Validate(new QuestionQuery()).IsValid);
        Assert.True(validator.Validate(new QuestionQuery { Exam = "all", Type = "all", Difficulty = "all", Status = "all" }).IsValid);
    }

    [Theory]
    [InlineData("status", "review")]
    [InlineData("type", "essay")]
    [InlineData("difficulty", "extreme")]
    [InlineData("exam", "cat")]
    public void A_filter_must_be_all_or_a_real_value(string field, string value)
    {
        var query = new QuestionQuery();
        switch (field)
        {
            case "status": query.Status = value; break;
            case "type": query.Type = value; break;
            case "difficulty": query.Difficulty = value; break;
            default: query.Exam = value; break;
        }

        Assert.False(new QuestionQueryValidator().Validate(query).IsValid);
    }

    [Fact]
    public void The_search_text_has_a_length_limit()
    {
        Assert.False(new QuestionQueryValidator().Validate(new QuestionQuery { Search = new string('s', 201) }).IsValid);
    }
}
