using Pariksha.Application.Dtos;
using Pariksha.Application.Validators;

namespace Pariksha.Application.Tests;

public sealed class ResultValidatorTests
{
    private readonly CorrectKeyRequestValidator _correct = new();

    private static CorrectKeyRequest Correct(string[]? keys = null, double? numeric = null, double? tolerance = null, string reason = "The printed key was wrong") =>
        new() { CorrectKeys = keys, NumericAnswer = numeric, NumericTolerance = tolerance, Reason = reason };

    [Fact]
    public void New_letters_with_a_reason_are_accepted()
    {
        Assert.True(_correct.Validate(Correct(["A", "C"])).IsValid);
    }

    [Fact]
    public void A_solution_is_optional_and_may_not_be_too_long()
    {
        var request = Correct(["A"]);

        Assert.True(_correct.Validate(request with { Solution = new RichTextDto { Html = "<p>It is A.</p>" } }).IsValid);

        var tooLong = _correct.Validate(request with { Solution = new RichTextDto { Html = new string('a', 50_001) } });
        Assert.Equal("solution", Assert.Single(tooLong.Errors).PropertyName);
        Assert.False(_correct.Validate(request with { Solution = new RichTextDto { Html = null! } }).IsValid);
    }

    [Fact]
    public void A_new_number_with_a_tolerance_is_accepted()
    {
        Assert.True(_correct.Validate(Correct(numeric: 9.8, tolerance: 0.05)).IsValid);
    }

    [Theory]
    [InlineData(new string[0], null)]
    [InlineData(new[] { "B" }, 4.0)]
    public void Exactly_one_of_letters_and_a_number_must_be_sent(string[] keys, double? number)
    {
        var result = _correct.Validate(Correct(keys, number));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.PropertyName == "correctKeys");
    }

    [Fact]
    public void A_letter_that_is_not_an_option_is_refused()
    {
        Assert.False(_correct.Validate(Correct(["G"])).IsValid);
    }

    [Fact]
    public void The_same_letter_twice_is_refused()
    {
        Assert.False(_correct.Validate(Correct(["A", "A"])).IsValid);
    }

    [Fact]
    public void A_tolerance_without_a_number_is_refused()
    {
        Assert.False(_correct.Validate(Correct(["A"], tolerance: 0.1)).IsValid);
    }

    [Fact]
    public void A_negative_tolerance_is_refused()
    {
        Assert.False(_correct.Validate(Correct(numeric: 1, tolerance: -0.1)).IsValid);
    }

    [Fact]
    public void A_number_that_is_not_finite_is_refused()
    {
        Assert.False(_correct.Validate(Correct(numeric: double.NaN)).IsValid);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("         ")]
    public void A_reason_under_ten_characters_is_refused(string reason)
    {
        Assert.False(_correct.Validate(Correct(["A"], reason: reason)).IsValid);
    }

    [Fact]
    public void A_reason_over_five_hundred_characters_is_refused()
    {
        Assert.False(_correct.Validate(Correct(["A"], reason: new string('x', 501))).IsValid);
    }

    [Theory]
    [InlineData("wrong-key", true)]
    [InlineData("wrong-solution", true)]
    [InlineData("unclear", true)]
    [InlineData("typo", true)]
    [InlineData("other", true)]
    [InlineData("rude", false)]
    [InlineData("", false)]
    public void An_issue_category_must_be_one_of_the_five(string category, bool valid)
    {
        var result = new ReportIssueRequestValidator().Validate(new ReportIssueRequest { Category = category, Note = "This looks wrong to me" });

        Assert.Equal(valid, result.IsValid);
    }

    [Fact]
    public void An_issue_note_must_be_between_ten_and_a_thousand_characters()
    {
        var validator = new ReportIssueRequestValidator();

        Assert.False(validator.Validate(new ReportIssueRequest { Category = "typo", Note = "too short" }).IsValid);
        Assert.True(validator.Validate(new ReportIssueRequest { Category = "typo", Note = new string('x', 1000) }).IsValid);
        Assert.False(validator.Validate(new ReportIssueRequest { Category = "typo", Note = new string('x', 1001) }).IsValid);
    }

    [Fact]
    public void A_bookmark_needs_both_ids()
    {
        var validator = new AddBookmarkRequestValidator();

        Assert.False(validator.Validate(new AddBookmarkRequest()).IsValid);
        Assert.True(validator.Validate(new AddBookmarkRequest { AttemptId = Guid.NewGuid(), QuestionId = Guid.NewGuid() }).IsValid);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("en", true)]
    [InlineData("hi", true)]
    [InlineData("ta", false)]
    public void The_question_language_is_english_or_hindi(string? language, bool valid)
    {
        var result = new UpdatePreferencesRequestValidator().Validate(new UpdatePreferencesRequest { QuestionLanguage = language });

        Assert.Equal(valid, result.IsValid);
    }
}
