using Pariksha.Application.Imports;

namespace Pariksha.Application.Tests;

public sealed class CsvFormatTests
{
    [Fact]
    public void Rows_and_cells_are_split_on_line_breaks_and_commas()
    {
        var rows = CsvFormat.Parse("a,b\r\n1,2\r\n");

        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { "a", "b" }, rows[0].ToArray());
        Assert.Equal(new[] { "1", "2" }, rows[1].ToArray());
    }

    [Fact]
    public void A_last_row_without_a_line_break_is_kept()
    {
        var rows = CsvFormat.Parse("a,b\n1,2");

        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { "1", "2" }, rows[1].ToArray());
    }

    [Fact]
    public void Quotes_protect_commas_and_line_breaks()
    {
        var rows = CsvFormat.Parse("x,\"a,b\",\"line one\nline two\"\n");

        Assert.Single(rows);
        Assert.Equal(new[] { "x", "a,b", "line one\nline two" }, rows[0].ToArray());
    }

    [Fact]
    public void A_doubled_quote_is_one_quote()
    {
        var rows = CsvFormat.Parse("\"say \"\"hi\"\"\"");

        Assert.Equal("say \"hi\"", rows[0][0]);
    }

    [Fact]
    public void A_byte_order_mark_is_ignored()
    {
        var rows = CsvFormat.Parse("﻿Name,City\n");

        Assert.Equal("Name", rows[0][0]);
    }

    [Fact]
    public void Empty_text_has_no_rows()
    {
        Assert.Empty(CsvFormat.Parse(string.Empty));
    }

    [Fact]
    public void What_is_written_can_be_read_back()
    {
        IReadOnlyList<IReadOnlyList<string>> rows =
        [
            new[] { "Row", "Problem" },
            new[] { "14", "Option C is empty, so \"Fill in\" it" },
            new[] { "15", "two\nlines" },
        ];

        var back = CsvFormat.Parse(CsvFormat.Write(rows));

        Assert.Equal(3, back.Count);
        Assert.Equal("Option C is empty, so \"Fill in\" it", back[1][1]);
        Assert.Equal("two\nlines", back[2][1]);
    }

    [Fact]
    public void A_cell_with_nothing_special_is_not_quoted()
    {
        Assert.Equal("a,b\r\n", CsvFormat.Write([new[] { "a", "b" }]));
    }
}

public sealed class RichCellTests
{
    [Fact]
    public void A_formula_between_dollar_signs_becomes_a_latex_span()
    {
        var converted = RichCell.FromCell("Mass $m$ kg");

        Assert.Null(converted.Problem);
        Assert.Equal("<p>Mass <span data-latex=\"m\"></span> kg</p>", converted.Html);
    }

    [Fact]
    public void Plain_text_is_escaped_and_line_breaks_become_br()
    {
        var converted = RichCell.FromCell("a < b & c\nd");

        Assert.Equal("<p>a &lt; b &amp; c<br>d</p>", converted.Html);
    }

    [Fact]
    public void Quotes_inside_a_formula_cannot_break_out_of_the_attribute()
    {
        var converted = RichCell.FromCell("$a\"b<c&d$");

        Assert.Equal("<p><span data-latex=\"a&quot;b&lt;c&amp;d\"></span></p>", converted.Html);
    }

    [Fact]
    public void An_empty_cell_is_empty_rich_text()
    {
        Assert.Equal(string.Empty, RichCell.FromCell(string.Empty).Html);
        Assert.Null(RichCell.FromCell(null).Problem);
    }

    [Fact]
    public void A_formula_that_is_not_closed_is_a_problem()
    {
        var converted = RichCell.FromCell("Speed is $v = d / t");

        Assert.Equal("A formula starts with $ but does not end with one", converted.Problem);
        Assert.Equal("Add the closing $ sign.", RichCell.FixFor(converted.Problem!));
    }

    [Fact]
    public void A_brace_that_is_not_closed_names_the_command_before_it()
    {
        var converted = RichCell.FromCell("$\\frac{1}{2$");

        Assert.Equal("Formula is not valid LaTeX: a brace is not closed after \\frac", converted.Problem);
        Assert.Equal("Add the missing closing brace.", RichCell.FixFor(converted.Problem!));
    }

    [Fact]
    public void A_closing_brace_with_no_opening_brace_is_a_problem()
    {
        Assert.Equal("a closing brace has no opening brace", RichCell.BracesProblem("x}"));
    }

    [Fact]
    public void An_escaped_brace_does_not_count()
    {
        Assert.Null(RichCell.BracesProblem("\\{ x \\}"));
    }
}

public sealed class DidYouMeanTests
{
    private static readonly string[] Subjects = ["Physics", "Chemistry", "Mathematics"];

    [Fact]
    public void A_missing_letter_is_found()
    {
        Assert.Equal("Physics", DidYouMean.Find("Pysics", Subjects));
    }

    [Fact]
    public void Case_does_not_matter()
    {
        Assert.Equal("Chemistry", DidYouMean.Find("chemistri", Subjects));
    }

    [Fact]
    public void A_long_shared_start_is_close_enough()
    {
        Assert.Equal("Gravitation", DidYouMean.Find("Gravity", ["Laws of Motion", "Gravitation"]));
    }

    [Fact]
    public void Nothing_close_gives_nothing()
    {
        Assert.Null(DidYouMean.Find("History", Subjects));
        Assert.Null(DidYouMean.Find("   ", Subjects));
    }
}

public sealed class SheetVocabularyTests
{
    [Theory]
    [InlineData("JEE Main", "jeemain")]
    [InlineData("  Single-Correct ", "singlecorrect")]
    [InlineData("Question text", "questiontext")]
    [InlineData("", "")]
    public void Names_are_compared_by_their_letters_and_digits(string typed, string expected)
    {
        Assert.Equal(expected, SheetVocabulary.Normal(typed));
    }

    [Fact]
    public void Exam_names_that_teachers_use_all_map_to_a_group()
    {
        Assert.Equal("jee", SheetVocabulary.ExamNames[SheetVocabulary.Normal("JEE Advanced")]);
        Assert.Equal("banking", SheetVocabulary.ExamNames[SheetVocabulary.Normal("Bank PO")]);
        Assert.Equal("ssc", SheetVocabulary.ExamNames[SheetVocabulary.Normal("SSC CGL")]);
    }
}
