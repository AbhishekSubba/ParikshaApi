using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Imports;
using Pariksha.Domain.Content;
using static Pariksha.Application.Tests.ContentTestData;

namespace Pariksha.Application.Tests;

public sealed class QuestionSheetCheckerTests
{
    private readonly IQuestionRepository _questions = Substitute.For<IQuestionRepository>();
    private readonly QuestionSheetChecker _checker;

    public QuestionSheetCheckerTests()
    {
        _questions
            .GetExistingStemHashesAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<string>>(new HashSet<string>()));
        _checker = new QuestionSheetChecker(_questions);
    }

    private async Task<CheckedQuestionSheet> Check(IReadOnlyList<IReadOnlyList<string>> rows, IReadOnlySet<Guid>? allowed = null)
    {
        var result = await _checker.CheckAsync(TestData.TenantId, rows, BuildIndex(), allowed, CancellationToken.None);
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        return result.Value;
    }

    private static string FixOf(CheckedQuestionSheet sheet, string column) =>
        sheet.Errors.Single(error => error.ColumnName == column).Fix;

    // ---- Keys of earlier papers ----

    [Fact]
    public async Task A_sheet_can_give_other_accepted_answers_and_dropped_questions()
    {
        var sheet = await Check(Sheet(
            SheetRow(("Also accept", "d | A")),
            SheetRow(("Question text", "Which ones?"), ("Type", "multiple"), ("Correct answer", "A,C"), ("Also accept", "A,B,C"), ("Marks to all", "Yes")),
            SheetRow(("Question text", "How many?"), ("Type", "numerical"), ("Correct answer", ""), ("Numeric answer", "0.5"), ("Tolerance", "0.01"), ("Also accept", "3.14 | 2 ± 0.5")),
            SheetRow(("Question text", "Nothing else?"), ("Marks to all", "no"))));

        Assert.Empty(sheet.Errors);
        var questions = sheet.Valid.Select(row => row.Question).ToList();
        Assert.Equal(new[] { "A", "D" }, questions[0].Alternates!.Select(answer => answer.Canonical));
        Assert.Equal("A,B,C", Assert.Single(questions[1].Alternates!).Canonical);
        Assert.Equal(new[] { new AlternateAnswer([], 2, 0.5).Canonical, new AlternateAnswer([], 3.14, 0.01).Canonical }, questions[2].Alternates!.Select(answer => answer.Canonical));
        Assert.Empty(questions[3].Alternates!);
        Assert.Equal(new[] { false, true, false, false }, questions.Select(question => question.MarksToAll));
    }

    [Theory]
    [InlineData("Also accept", "E")]
    [InlineData("Also accept", "A,C")]
    [InlineData("Also accept", "B")]
    [InlineData("Marks to all", "maybe")]
    public async Task A_key_that_does_not_fit_is_reported(string column, string value) =>
        Assert.NotEmpty(FixOf(await Check(Sheet(SheetRow((column, value)))), column));

    [Fact]
    public async Task A_cell_with_very_many_answers_is_refused_quickly()
    {
        var row = SheetRow(("Type", "numerical"), ("Correct answer", ""), ("Numeric answer", "-1"), ("Also accept", string.Join('|', Enumerable.Range(0, 300_000))));

        Assert.Contains("more than 5", (await Check(Sheet(row)).WaitAsync(TimeSpan.FromSeconds(10))).Errors.Single().Message);
    }

    [Theory]
    [InlineData("Numeric answer", "1e305")]
    [InlineData("Also accept", "1e305")]
    [InlineData("Also accept", "3 ± -1")]
    [InlineData("Also accept", "3 ± 1 ± 1")]
    public async Task A_number_the_database_would_refuse_is_reported_in_the_sheet(string column, string value)
    {
        var cells = new Dictionary<string, string> { ["Type"] = "numerical", ["Correct answer"] = "", ["Numeric answer"] = "1", [column] = value };

        Assert.NotEmpty(FixOf(await Check(Sheet(SheetRow(cells.Select(pair => (pair.Key, pair.Value)).ToArray()))), column));
    }

    // ---- The good row ----

    [Fact]
    public async Task A_good_row_becomes_a_draft_question_ready_to_save()
    {
        var sheet = await Check(Sheet(SheetRow()));

        Assert.Equal(1, sheet.TotalRows);
        Assert.Equal(0, sheet.ErrorRows);
        Assert.Empty(sheet.Errors);

        var question = Assert.Single(sheet.Valid).Question;
        Assert.Equal("jee", question.Family);
        Assert.Equal(PhysicsId, question.SubjectId);
        Assert.Equal(MotionId, question.TopicId);
        Assert.Equal("single", question.Type);
        Assert.Equal("medium", question.Difficulty);
        Assert.Equal("draft", question.Status);
        Assert.Contains("<span data-latex=\"2\"></span>", question.StemHtml);
        Assert.StartsWith("A block of mass 2 kg", question.StemText);
        Assert.Equal(64, question.StemHash.Length);

        // The marking of a JEE single-answer question: 4 for a right answer, 1 lost for a wrong one.
        Assert.Equal(4m, question.Marks);
        Assert.Equal(1m, question.Negative);

        Assert.Equal(new[] { "A", "B", "C", "D" }, question.Options.Select(option => option.Key).ToArray());
        Assert.Equal(new[] { "B" }, question.Options.Where(option => option.Correct).Select(option => option.Key).ToArray());
    }

    [Fact]
    public async Task Names_are_matched_without_regard_to_case_and_exam_words_are_understood()
    {
        var sheet = await Check(Sheet(SheetRow(("Exam", "JEE Main"), ("Subject", "physics"), ("Topic", "LAWS OF MOTION"), ("Type", "MCQ"), ("Difficulty", "Medium"))));

        var question = Assert.Single(sheet.Valid).Question;
        Assert.Equal("jee", question.Family);
        Assert.Equal("single", question.Type);
    }

    [Fact]
    public async Task Other_names_for_the_columns_are_understood()
    {
        var header = QuestionSheetTemplate.Header.Select(name => name switch
        {
            "Question text" => "Question",
            "Correct answer" => "Answer",
            "Difficulty" => "Level",
            _ => name,
        }).ToList();
        var rows = new List<IReadOnlyList<string>> { header, SheetRow() };

        var sheet = await Check(rows);

        Assert.Single(sheet.Valid);
    }

    [Fact]
    public async Task A_numerical_question_keeps_its_answer_and_tolerance_and_has_no_options()
    {
        var sheet = await Check(Sheet(SheetRow(("Type", "numerical"), ("Option A", ""), ("Option B", ""), ("Option C", ""), ("Option D", ""), ("Correct answer", ""), ("Numeric answer", "1,250.5"), ("Tolerance", "0.5"))));

        var question = Assert.Single(sheet.Valid).Question;
        Assert.Equal(1250.5, question.NumericAnswer);
        Assert.Equal(0.5, question.NumericTolerance);
        Assert.Empty(question.Options);
        Assert.Equal(0m, question.Negative);
    }

    [Fact]
    public async Task A_multiple_answer_question_may_name_several_options()
    {
        var sheet = await Check(Sheet(SheetRow(("Type", "multiple"), ("Correct answer", "a, C"))));

        var question = Assert.Single(sheet.Valid).Question;
        Assert.Equal(new[] { "A", "C" }, question.Options.Where(option => option.Correct).Select(option => option.Key).ToArray());
        Assert.Equal(2m, question.Negative);
    }

    [Fact]
    public async Task Marks_in_the_sheet_replace_the_exam_pattern_and_the_sign_of_the_penalty_does_not_matter()
    {
        var sheet = await Check(Sheet(SheetRow(("Marks", "3"), ("Negative marks", "-0.75"))));

        var question = Assert.Single(sheet.Valid).Question;
        Assert.Equal(3m, question.Marks);
        Assert.Equal(0.75m, question.Negative);
    }

    [Fact]
    public async Task A_picture_link_is_kept_with_a_description()
    {
        var sheet = await Check(Sheet(SheetRow(("Image URL", "https://cdn.example.in/figures/q1.png?v=2"))));

        var question = Assert.Single(sheet.Valid).Question;
        Assert.Equal("https://cdn.example.in/figures/q1.png?v=2", question.FigureUrl);
        Assert.Equal("Figure for the Laws of Motion", question.FigureAlt);
    }

    // ---- Problems, row by row ----

    [Fact]
    public async Task An_unknown_exam_is_reported_with_what_to_use_instead()
    {
        var sheet = await Check(Sheet(SheetRow(("Exam", "CAT"))));

        var error = Assert.Single(sheet.Errors);
        Assert.Equal(2, error.RowNumber);
        Assert.Equal("Exam", error.ColumnName);
        Assert.Equal("\"CAT\" is not an exam we teach.", error.Message);
        Assert.Equal("Use JEE, NEET, UPSC, SSC or Banking.", error.Fix);
        Assert.Empty(sheet.Valid);
    }

    [Fact]
    public async Task A_misspelled_subject_gets_a_suggestion()
    {
        var sheet = await Check(Sheet(SheetRow(("Subject", "Pysics"))));

        var error = Assert.Single(sheet.Errors);
        Assert.Equal("Subject \"Pysics\" was not found for JEE.", error.Message);
        Assert.Equal("Did you mean \"Physics\"?", error.Fix);
    }

    [Fact]
    public async Task A_subject_from_another_exam_is_not_found()
    {
        var sheet = await Check(Sheet(SheetRow(("Subject", "Biology"))));

        var error = Assert.Single(sheet.Errors);
        Assert.Equal("Use one of: Physics, Mathematics.", error.Fix);
    }

    [Fact]
    public async Task A_wrong_topic_gets_a_suggestion_from_the_subjects_topics()
    {
        var sheet = await Check(Sheet(SheetRow(("Topic", "Gravity"))));

        var error = Assert.Single(sheet.Errors);
        Assert.Equal("Topic", error.ColumnName);
        Assert.Equal("Topic \"Gravity\" was not found in Physics.", error.Message);
        Assert.Equal("Did you mean \"Gravitation\"?", error.Fix);
    }

    [Fact]
    public async Task An_unknown_difficulty_word_points_to_the_one_meant()
    {
        var sheet = await Check(Sheet(SheetRow(("Difficulty", "Tough"))));

        Assert.Equal("Use \"Hard\".", FixOf(sheet, "Difficulty"));
    }

    [Fact]
    public async Task A_type_we_cannot_import_is_reported()
    {
        var sheet = await Check(Sheet(SheetRow(("Type", "passage"))));

        var error = Assert.Single(sheet.Errors);
        Assert.Equal("\"passage\" is not a question type we can import.", error.Message);
        Assert.Equal("Use Single, Multiple or Numerical.", error.Fix);
    }

    [Fact]
    public async Task An_empty_option_is_reported_for_single_answer_questions()
    {
        var sheet = await Check(Sheet(SheetRow(("Option C", ""))));

        var error = Assert.Single(sheet.Errors);
        Assert.Equal("Option C", error.ColumnName);
        Assert.Equal("Option C is empty. Single-correct questions need four options.", error.Message);
        Assert.Equal("Fill in option C.", error.Fix);
    }

    [Theory]
    [InlineData("E", "\"E\" is not a valid answer. Use A, B, C or D.")]
    [InlineData("", "The correct answer is empty.")]
    [InlineData("A,B", "A single-correct question has exactly one answer.")]
    public async Task A_single_answer_question_needs_one_letter_from_a_to_d(string answer, string message)
    {
        var sheet = await Check(Sheet(SheetRow(("Correct answer", answer))));

        var error = Assert.Single(sheet.Errors);
        Assert.Equal("Correct answer", error.ColumnName);
        Assert.Equal(message, error.Message);
    }

    [Fact]
    public async Task A_multiple_answer_question_needs_at_least_one_letter()
    {
        var sheet = await Check(Sheet(SheetRow(("Type", "multiple"), ("Correct answer", ""))));

        var error = Assert.Single(sheet.Errors);
        Assert.Equal("A multiple-correct question needs at least one correct option.", error.Message);
        Assert.Equal("Enter answers like A,C.", error.Fix);
    }

    [Theory]
    [InlineData("", "Numerical questions need a numeric answer.")]
    [InlineData("seven", "The value \"seven\" is not a number.")]
    public async Task A_numerical_question_needs_a_number(string numeric, string message)
    {
        var sheet = await Check(Sheet(SheetRow(("Type", "numerical"), ("Numeric answer", numeric))));

        var error = Assert.Single(sheet.Errors);
        Assert.Equal("Numeric answer", error.ColumnName);
        Assert.Equal(message, error.Message);
    }

    [Fact]
    public async Task A_negative_tolerance_is_reported()
    {
        var sheet = await Check(Sheet(SheetRow(("Type", "numerical"), ("Numeric answer", "7"), ("Tolerance", "-1"))));

        Assert.Equal("Tolerance", Assert.Single(sheet.Errors).ColumnName);
    }

    [Fact]
    public async Task A_formula_with_a_missing_brace_is_reported_with_how_to_fix_it()
    {
        var sheet = await Check(Sheet(SheetRow(("Question text", "Find $\\frac{1}{2 k x^2$ when x is 2"))));

        var error = Assert.Single(sheet.Errors);
        Assert.Equal("Question text", error.ColumnName);
        Assert.Equal("Formula is not valid LaTeX: a brace is not closed after \\frac.", error.Message);
        Assert.Equal("Add the missing closing brace.", error.Fix);
    }

    [Fact]
    public async Task A_formula_with_no_closing_dollar_is_reported()
    {
        var sheet = await Check(Sheet(SheetRow(("Solution", "Use $v = u + at"))));

        var error = Assert.Single(sheet.Errors);
        Assert.Equal("Solution", error.ColumnName);
        Assert.Equal("Add the closing $ sign.", error.Fix);
    }

    [Theory]
    [InlineData("minus one")]
    [InlineData("25")]
    public async Task A_penalty_that_is_not_a_number_up_to_the_limit_is_reported(string negative)
    {
        var sheet = await Check(Sheet(SheetRow(("Negative marks", negative))));

        Assert.Equal("Negative marks", Assert.Single(sheet.Errors).ColumnName);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("21")]
    [InlineData("1.234")]
    public async Task Marks_must_be_a_number_in_range_with_at_most_two_decimals(string marks)
    {
        var sheet = await Check(Sheet(SheetRow(("Marks", marks))));

        Assert.Equal("Marks", Assert.Single(sheet.Errors).ColumnName);
    }

    [Theory]
    [InlineData("http://cdn.example.in/a.png")]
    [InlineData("https://cdn.example.in/a.pdf")]
    [InlineData("not a link")]
    public async Task A_picture_link_must_be_an_https_link_to_an_image(string link)
    {
        var sheet = await Check(Sheet(SheetRow(("Image URL", link))));

        var error = Assert.Single(sheet.Errors);
        Assert.Equal("Image URL", error.ColumnName);
        Assert.Equal("This is not a link to an image.", error.Message);
    }

    [Fact]
    public async Task One_row_with_several_problems_counts_as_one_row_with_errors()
    {
        var sheet = await Check(Sheet(SheetRow(("Exam", "CAT"), ("Type", "essay"), ("Question text", ""))));

        Assert.True(sheet.Errors.Count >= 3);
        Assert.Equal(1, sheet.ErrorRows);
        Assert.All(sheet.Errors, error => Assert.Equal(2, error.RowNumber));
    }

    // ---- The sheet as a whole ----

    [Fact]
    public async Task Blank_rows_are_skipped_and_row_numbers_stay_the_ones_excel_shows()
    {
        var blank = Enumerable.Repeat(string.Empty, QuestionSheetTemplate.Header.Count).ToArray();
        var sheet = await Check(Sheet(
            SheetRow(),
            blank,
            SheetRow(("Question text", "A second question about a spring"), ("Exam", "CAT"))));

        Assert.Equal(2, sheet.TotalRows);
        Assert.Equal(4, Assert.Single(sheet.Errors.Select(error => error.RowNumber).Distinct()));
    }

    [Fact]
    public async Task A_question_repeated_in_the_sheet_is_skipped_as_a_duplicate()
    {
        var sheet = await Check(Sheet(
            SheetRow(),
            SheetRow(("Question text", "  a BLOCK of mass $2$ kg is pulled with a force of $10$ N.  Its acceleration is:"))));

        Assert.Equal(2, sheet.TotalRows);
        Assert.Single(sheet.Valid);
        Assert.Equal(1, sheet.DuplicateRows);
        Assert.Equal(0, sheet.ErrorRows);
    }

    [Fact]
    public async Task A_question_already_in_the_bank_is_skipped_as_a_duplicate()
    {
        var first = await Check(Sheet(SheetRow()));
        var hash = first.Valid[0].Question.StemHash;
        _questions
            .GetExistingStemHashesAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<string>>(new HashSet<string> { hash }));

        var sheet = await Check(Sheet(SheetRow()));

        Assert.Empty(sheet.Valid);
        Assert.Equal(1, sheet.DuplicateRows);
    }

    [Fact]
    public async Task A_teacher_limited_to_some_subjects_cannot_import_into_others()
    {
        IReadOnlySet<Guid> onlyMaths = new HashSet<Guid> { MathsId };

        var sheet = await Check(Sheet(SheetRow()), onlyMaths);

        var error = Assert.Single(sheet.Errors);
        Assert.Equal("Subject", error.ColumnName);
        Assert.Contains("only in the subjects you were given", error.Message);
        Assert.Empty(sheet.Valid);
    }

    [Fact]
    public async Task A_missing_required_column_stops_the_check_and_names_the_column()
    {
        var header = QuestionSheetTemplate.Header.Where(name => name != "Topic").ToList();

        var result = await _checker.CheckAsync(TestData.TenantId, [header, SheetRow()], BuildIndex(), null, CancellationToken.None);

        Assert.Equal("IMPORT_COLUMNS_MISSING", result.Error.Code);
        Assert.Contains("Topic", result.Error.Message);
    }

    [Fact]
    public async Task A_sheet_with_only_a_header_is_empty()
    {
        var result = await _checker.CheckAsync(TestData.TenantId, Sheet(), BuildIndex(), null, CancellationToken.None);

        Assert.Equal("IMPORT_EMPTY", result.Error.Code);
    }

    [Fact]
    public async Task A_sheet_of_only_blank_rows_is_empty()
    {
        var blank = Enumerable.Repeat(string.Empty, QuestionSheetTemplate.Header.Count).ToArray();

        var result = await _checker.CheckAsync(TestData.TenantId, Sheet(blank, blank), BuildIndex(), null, CancellationToken.None);

        Assert.Equal("IMPORT_EMPTY", result.Error.Code);
    }

    [Fact]
    public async Task More_than_five_thousand_rows_are_refused_before_any_is_checked()
    {
        var rows = Enumerable.Range(0, ImportLimits.MaxRows + 1).Select(_ => SheetRow()).ToArray();

        var result = await _checker.CheckAsync(TestData.TenantId, Sheet(rows), BuildIndex(), null, CancellationToken.None);

        Assert.Equal("IMPORT_TOO_MANY_ROWS", result.Error.Code);
        await _questions.DidNotReceiveWithAnyArgs().GetExistingStemHashesAsync(default, default!, default);
    }
}
