using Pariksha.Domain.Content;

namespace Pariksha.Domain.Tests;

public sealed class RichTextRulesTests
{
    [Fact]
    public void Plain_text_has_no_tags_and_decodes_entities()
    {
        Assert.Equal("Force & mass", RichTextRules.ToPlainText("<p>Force &amp; <b>mass</b></p>"));
    }

    [Fact]
    public void A_formula_is_written_out_as_its_latex()
    {
        var text = RichTextRules.ToPlainText("<p>Speed is <span data-latex=\"v=\\frac{d}{t}\"></span> here</p>");

        Assert.Equal("Speed is v=\\frac{d}{t} here", text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("<p></p>")]
    [InlineData("<p> &nbsp; </p>")]
    [InlineData("<p><br></p>")]
    public void Nothing_to_read_is_blank(string html)
    {
        Assert.True(RichTextRules.IsBlank(html));
    }

    [Fact]
    public void A_formula_alone_is_content()
    {
        Assert.False(RichTextRules.IsBlank("<p><span data-latex=\"x^2\"></span></p>"));
    }

    [Fact]
    public void The_stem_fingerprint_ignores_case_and_spacing()
    {
        Assert.Equal(RichTextRules.StemHash("A  Block of   mass"), RichTextRules.StemHash(" a block OF mass "));
    }

    [Fact]
    public void Different_stems_have_different_fingerprints()
    {
        Assert.NotEqual(RichTextRules.StemHash("A block of mass 2 kg"), RichTextRules.StemHash("A block of mass 3 kg"));
    }

    [Fact]
    public void The_fingerprint_is_64_lower_case_hex_digits_and_a_blank_stem_has_none()
    {
        var hash = RichTextRules.StemHash("anything");

        Assert.Equal(64, hash.Length);
        Assert.Matches("^[0-9a-f]{64}$", hash);
        Assert.Equal(string.Empty, RichTextRules.StemHash("   "));
    }
}

public sealed class QuestionChecklistTests
{
    private static readonly IReadOnlyList<ChecklistOption> FourOptions =
    [
        new("A", "<p>a</p>", false),
        new("B", "<p>b</p>", true),
        new("C", "<p>c</p>", false),
        new("D", "<p>d</p>", false),
    ];

    private static ChecklistInput Single(IReadOnlyList<ChecklistOption>? options = null, string stem = "<p>Q</p>", string solution = "<p>S</p>") =>
        new(QuestionTypes.Single, stem, solution, options ?? FourOptions, false, false, string.Empty);

    [Fact]
    public void A_complete_single_answer_question_has_nothing_missing()
    {
        Assert.Empty(QuestionChecklist.Missing(Single()));
    }

    [Fact]
    public void A_blank_stem_and_a_blank_solution_are_reported()
    {
        var missing = QuestionChecklist.Missing(Single(stem: "<p></p>", solution: string.Empty));

        Assert.Equal(new[] { QuestionChecklist.Stem, QuestionChecklist.Solution }, missing.ToArray());
    }

    [Fact]
    public void An_empty_option_is_reported()
    {
        IReadOnlyList<ChecklistOption> options = [new("A", "<p>a</p>", false), new("B", "", true), new("C", "<p>c</p>", false), new("D", "<p>d</p>", false)];

        Assert.Equal(new[] { QuestionChecklist.Options }, QuestionChecklist.Missing(Single(options)).ToArray());
    }

    [Fact]
    public void A_single_answer_question_needs_exactly_one_correct_option()
    {
        IReadOnlyList<ChecklistOption> two = [new("A", "a", true), new("B", "b", true), new("C", "c", false), new("D", "d", false)];
        IReadOnlyList<ChecklistOption> none = [new("A", "a", false), new("B", "b", false), new("C", "c", false), new("D", "d", false)];

        Assert.Equal(new[] { QuestionChecklist.Answer }, QuestionChecklist.Missing(Single(two)).ToArray());
        Assert.Equal(new[] { QuestionChecklist.Answer }, QuestionChecklist.Missing(Single(none)).ToArray());
    }

    [Fact]
    public void A_multiple_answer_question_needs_at_least_one_correct_option()
    {
        IReadOnlyList<ChecklistOption> two = [new("A", "a", true), new("B", "b", true), new("C", "c", false), new("D", "d", false)];
        IReadOnlyList<ChecklistOption> none = [new("A", "a", false), new("B", "b", false), new("C", "c", false), new("D", "d", false)];

        Assert.Empty(QuestionChecklist.Missing(Single(two) with { Type = QuestionTypes.Multiple }));
        Assert.Equal(new[] { QuestionChecklist.Answer }, QuestionChecklist.Missing(Single(none) with { Type = QuestionTypes.Multiple }).ToArray());
    }

    [Fact]
    public void A_numerical_question_needs_a_numeric_answer_and_no_options()
    {
        var numerical = new ChecklistInput(QuestionTypes.Numerical, "<p>Q</p>", "<p>S</p>", [], false, false, string.Empty);

        Assert.Equal(new[] { QuestionChecklist.Numeric }, QuestionChecklist.Missing(numerical).ToArray());
        Assert.Empty(QuestionChecklist.Missing(numerical with { HasNumericAnswer = true }));
    }

    [Fact]
    public void A_passage_question_needs_a_passage_with_text()
    {
        var passage = Single() with { Type = QuestionTypes.Passage };

        Assert.Equal(new[] { QuestionChecklist.Passage }, QuestionChecklist.Missing(passage).ToArray());
        Assert.Equal(new[] { QuestionChecklist.Passage }, QuestionChecklist.Missing(passage with { HasPassage = true, PassageBodyHtml = "<p></p>" }).ToArray());
        Assert.Empty(QuestionChecklist.Missing(passage with { HasPassage = true, PassageBodyHtml = "<p>Read this.</p>" }));
    }
}

public sealed class MarkingDefaultsTests
{
    [Theory]
    [InlineData("jee", "single", 4, 1)]
    [InlineData("jee", "multiple", 4, 2)]
    [InlineData("jee", "numerical", 4, 0)]
    [InlineData("jee", "passage", 4, 1)]
    [InlineData("neet", "single", 4, 1)]
    [InlineData("neet", "numerical", 4, 0)]
    [InlineData("ssc", "single", 2, 0.5)]
    [InlineData("banking", "single", 1, 0.25)]
    [InlineData("banking", "numerical", 1, 0)]
    public void Marking_follows_the_exam_pattern(string family, string type, double correct, double lost)
    {
        var (actualCorrect, actualLost) = MarkingDefaults.For(family, type);

        Assert.Equal((decimal)correct, actualCorrect);
        Assert.Equal((decimal)lost, actualLost);
    }

    [Fact]
    public void Upsc_loses_two_thirds_of_a_mark_rounded_to_two_decimals()
    {
        Assert.Equal((2m, 0.67m), MarkingDefaults.For(ExamFamilies.Upsc, QuestionTypes.Single));
    }
}

public sealed class AnswerKeyTests
{
    private static AnswerKey Key(string type = "single", decimal marks = 4, decimal lost = 1, string[]? correct = null, double? numeric = null, double? tolerance = null) =>
        new(type, marks, lost, numeric, tolerance, ["A", "B", "C", "D"], correct ?? ["B"]);

    [Fact]
    public void The_same_key_in_another_order_is_the_same()
    {
        var a = Key(type: "multiple", correct: ["A", "C"]);
        var b = Key(type: "multiple", correct: ["C", "A"]);

        Assert.True(a.SameAs(b));
    }

    [Fact]
    public void A_different_correct_option_is_a_different_key()
    {
        Assert.False(Key(correct: ["B"]).SameAs(Key(correct: ["C"])));
    }

    [Fact]
    public void Marks_type_and_numeric_answer_are_part_of_the_key()
    {
        Assert.False(Key().SameAs(Key(marks: 5)));
        Assert.False(Key().SameAs(Key(lost: 2)));
        Assert.False(Key().SameAs(Key(type: "multiple")));
        Assert.False(Key(type: "numerical", numeric: 7, tolerance: 0).SameAs(Key(type: "numerical", numeric: 7, tolerance: 0.5)));
        Assert.True(Key(type: "numerical", numeric: 7, tolerance: 0).SameAs(Key(type: "numerical", numeric: 7, tolerance: 0)));
    }
}
