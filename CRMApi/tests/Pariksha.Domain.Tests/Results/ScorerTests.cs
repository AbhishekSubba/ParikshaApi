using Pariksha.Domain.Attempts;
using Pariksha.Domain.Results;

namespace Pariksha.Domain.Tests.Results;

public class ScorerTests
{
    private static readonly Guid SectionOne = Guid.Parse("00000000-0000-7000-8000-000000000c01");
    private static readonly Guid SectionTwo = Guid.Parse("00000000-0000-7000-8000-000000000c02");

    private static Guid Id(int number) => Guid.Parse($"00000000-0000-7000-8000-0000000003{number:00}");

    private static readonly string[] Letters = ["A", "B", "C", "D"];

    private static ScoringQuestion Choice(
        int number,
        string type = ScoredQuestionTypes.Single,
        string[]? correct = null,
        decimal marks = 4,
        decimal negative = 1,
        decimal unattempted = 0,
        decimal? partial = null,
        Guid? section = null,
        int sectionOrder = 1,
        int? limit = null,
        string sectionName = "Physics",
        string topic = "Mechanics") =>
        new(
            Id(number),
            section ?? SectionOne,
            sectionName,
            sectionOrder,
            number,
            limit,
            type,
            marks,
            negative,
            unattempted,
            partial,
            null,
            null,
            sectionName,
            topic,
            "medium",
            null,
            Letters,
            (correct ?? ["B"]).ToHashSet());

    private static ScoringQuestion Numeric(int number, double answer, double? tolerance = null, decimal marks = 4, decimal negative = 0, Guid? section = null, int sectionOrder = 1) =>
        new(
            Id(number),
            section ?? SectionOne,
            "Physics",
            sectionOrder,
            number,
            null,
            ScoredQuestionTypes.Numerical,
            marks,
            negative,
            0,
            null,
            answer,
            tolerance,
            "Physics",
            "Optics",
            "hard",
            null,
            [],
            new HashSet<string>());

    private static SavedAnswerRecord Answer(int number, string[]? keys = null, string numeric = "", int seconds = 30) =>
        new() { QuestionId = Id(number), SelectedKeys = keys ?? [], NumericText = numeric, Status = "answered", TimeSpentSeconds = seconds };

    private static ScoreCard Score(ScoringQuestion[] questions, SavedAnswerRecord[] answers, long seed = 1, bool shuffleQuestions = false, bool shuffleOptions = false) =>
        Scorer.Score(questions, answers, seed, shuffleQuestions, shuffleOptions);

    // ------------------------------------------------------------------ Choice questions

    [Fact]
    public void A_single_answer_question_is_right_only_for_exactly_the_right_option()
    {
        var card = Score([Choice(1), Choice(2), Choice(3)], [Answer(1, ["B"]), Answer(2, ["A"])]);

        Assert.Equal(3m, card.Score);          // +4, -1, 0
        Assert.Equal(12m, card.MaxScore);
        Assert.Equal(1, card.Correct);
        Assert.Equal(1, card.Wrong);
        Assert.Equal(1, card.Skipped);
        Assert.Equal(2, card.Attempted);
        Assert.Equal(50m, card.Accuracy);
        Assert.Equal(4m, card.MarksGained);
        Assert.Equal(1m, card.MarksLost);
    }

    [Fact]
    public void Two_options_on_a_single_answer_question_is_wrong_even_if_one_is_right()
    {
        var card = Score([Choice(1)], [Answer(1, ["A", "B"])]);

        Assert.Equal(-1m, card.Score);
        Assert.Equal(QuestionOutcomes.Wrong, card.Questions[0].Outcome);
    }

    [Fact]
    public void A_question_the_student_saved_without_choosing_anything_is_skipped()
    {
        var card = Score([Choice(1, unattempted: -0.5m)], [Answer(1)]);

        Assert.Equal(QuestionOutcomes.Skipped, card.Questions[0].Outcome);
        Assert.Equal(-0.5m, card.Score);
        Assert.Equal(0, card.Attempted);
        Assert.Equal(0m, card.Accuracy);
    }

    [Fact]
    public void A_multiple_answer_question_is_right_with_exactly_the_right_options()
    {
        var card = Score([Choice(1, ScoredQuestionTypes.Multiple, ["A", "C"])], [Answer(1, ["C", "A"])]);

        Assert.Equal(QuestionOutcomes.Correct, card.Questions[0].Outcome);
        Assert.Equal(4m, card.Score);
        Assert.Equal(new[] { "A", "C" }, card.Questions[0].SelectedKeys.ToArray());
    }

    [Fact]
    public void A_multiple_answer_question_with_a_wrong_option_among_the_chosen_is_wrong()
    {
        var card = Score([Choice(1, ScoredQuestionTypes.Multiple, ["A", "C"], partial: 1)], [Answer(1, ["A", "D"])]);

        Assert.Equal(QuestionOutcomes.Wrong, card.Questions[0].Outcome);
        Assert.Equal(-1m, card.Score);
    }

    [Fact]
    public void Some_of_the_right_options_earn_partial_marks_when_the_section_gives_them()
    {
        var card = Score([Choice(1, ScoredQuestionTypes.Multiple, ["A", "B", "C"], marks: 4, partial: 1)], [Answer(1, ["A", "C"])]);

        Assert.Equal(QuestionOutcomes.Partial, card.Questions[0].Outcome);
        Assert.Equal(2m, card.Score);
        Assert.Equal(1, card.Partial);
        Assert.Equal(1, card.Attempted);
        Assert.Equal(0m, card.Accuracy);   // partly right is not counted as right
    }

    [Fact]
    public void Partial_marks_never_go_above_the_full_marks()
    {
        var card = Score([Choice(1, ScoredQuestionTypes.Multiple, ["A", "B", "C", "D"], marks: 4, partial: 3)], [Answer(1, ["A", "B", "C"])]);

        Assert.Equal(4m, card.Score);
    }

    [Fact]
    public void Some_of_the_right_options_are_wrong_when_the_section_gives_no_partial_marks()
    {
        var card = Score([Choice(1, ScoredQuestionTypes.Multiple, ["A", "B"])], [Answer(1, ["A"])]);

        Assert.Equal(QuestionOutcomes.Wrong, card.Questions[0].Outcome);
        Assert.Equal(-1m, card.Score);
    }

    [Fact]
    public void A_letter_the_question_does_not_have_is_ignored()
    {
        var card = Score([Choice(1)], [Answer(1, ["B", "Z"])]);

        Assert.Equal(QuestionOutcomes.Correct, card.Questions[0].Outcome);
    }

    // ------------------------------------------------------------------ Numerical

    [Theory]
    [InlineData("9.8", QuestionOutcomes.Correct)]
    [InlineData(" 9.8 ", QuestionOutcomes.Correct)]
    [InlineData("9.80", QuestionOutcomes.Correct)]
    [InlineData("9.81", QuestionOutcomes.Wrong)]
    [InlineData("abc", QuestionOutcomes.Wrong)]
    [InlineData("9,8", QuestionOutcomes.Wrong)]
    [InlineData("", QuestionOutcomes.Skipped)]
    [InlineData("   ", QuestionOutcomes.Skipped)]
    public void A_numerical_answer_must_match_when_there_is_no_tolerance(string typed, string expected)
    {
        var card = Score([Numeric(1, 9.8)], [Answer(1, numeric: typed)]);

        Assert.Equal(expected, card.Questions[0].Outcome);
    }

    [Theory]
    [InlineData("3.14", QuestionOutcomes.Correct)]
    [InlineData("3.15", QuestionOutcomes.Correct)]
    [InlineData("3.13", QuestionOutcomes.Correct)]
    [InlineData("3.16", QuestionOutcomes.Wrong)]
    [InlineData("3.12", QuestionOutcomes.Wrong)]
    public void A_numerical_answer_within_the_tolerance_is_right_and_the_edge_counts(string typed, string expected)
    {
        var card = Score([Numeric(1, 3.14, tolerance: 0.01)], [Answer(1, numeric: typed)]);

        Assert.Equal(expected, card.Questions[0].Outcome);
    }

    [Fact]
    public void A_negative_number_typed_with_the_typographic_minus_sign_is_read()
    {
        var card = Score([Numeric(1, -2)], [Answer(1, numeric: "−2")]);

        Assert.Equal(QuestionOutcomes.Correct, card.Questions[0].Outcome);
    }

    [Fact]
    public void A_numerical_answer_keeps_the_text_the_student_typed()
    {
        var card = Score([Numeric(1, 2)], [Answer(1, numeric: " 2.0 ")]);

        Assert.Equal("2.0", card.Questions[0].NumericText);
        Assert.Empty(card.Questions[0].SelectedKeys);
    }

    [Theory]
    [InlineData("1e3", 1000.0, true)]
    [InlineData("-0.5", -0.5, true)]
    [InlineData("1 000", 1000.0, true)]
    [InlineData("NaN", 0.0, false)]
    [InlineData("Infinity", 0.0, false)]
    [InlineData("1/2", 0.0, false)]
    public void Numbers_are_read_with_a_dot_and_without_surprises(string text, double expected, bool parsed)
    {
        var ok = Scorer.TryParseNumber(text, out var value);

        Assert.Equal(parsed, ok);
        if (parsed)
        {
            Assert.Equal(expected, value, 9);
        }
    }

    // ------------------------------------------------------------------ Marks and totals

    [Fact]
    public void Marks_gained_and_lost_add_up_to_the_score()
    {
        var card = Score(
            [Choice(1), Choice(2), Choice(3), Choice(4, negative: 2)],
            [Answer(1, ["B"]), Answer(2, ["B"]), Answer(3, ["A"]), Answer(4, ["A"])]);

        Assert.Equal(8m, card.MarksGained);
        Assert.Equal(3m, card.MarksLost);
        Assert.Equal(5m, card.Score);
        Assert.Equal(card.MarksGained - card.MarksLost, card.Score);
    }

    [Fact]
    public void The_marks_of_each_section_add_up_to_the_score_and_each_section_has_its_own_maximum()
    {
        var card = Score(
            [Choice(1), Choice(2), Choice(3, section: SectionTwo, sectionOrder: 2, marks: 2, sectionName: "Chemistry")],
            [Answer(1, ["B"]), Answer(2, ["A"]), Answer(3, ["B"])]);

        Assert.Equal(2, card.Sections.Count);
        Assert.Equal(3m, card.Sections[0].Score);
        Assert.Equal(8m, card.Sections[0].MaxScore);
        Assert.Equal(2m, card.Sections[1].Score);
        Assert.Equal(2m, card.Sections[1].MaxScore);
        Assert.Equal(card.Score, card.Sections.Sum(section => section.Score));
        Assert.Equal(10m, card.MaxScore);
    }

    [Fact]
    public void Time_spent_is_added_up_for_each_section()
    {
        var card = Score([Choice(1), Choice(2)], [Answer(1, ["B"], seconds: 40), Answer(2, ["A"], seconds: 25)]);

        Assert.Equal(65, card.Sections[0].TimeSeconds);
    }

    [Fact]
    public void Marks_are_rounded_to_two_places()
    {
        var card = Score([Choice(1, marks: 1.333m, negative: 0)], [Answer(1, ["B"])]);

        Assert.Equal(1.33m, card.Score);
    }

    [Fact]
    public void Scoring_twice_gives_the_same_marks()
    {
        ScoringQuestion[] questions = [Choice(1), Choice(2), Choice(3, ScoredQuestionTypes.Multiple, ["A", "B"], partial: 1)];
        SavedAnswerRecord[] answers = [Answer(1, ["B"]), Answer(2, ["C"]), Answer(3, ["A"])];

        var first = Score(questions, answers, seed: 77, shuffleQuestions: true, shuffleOptions: true);
        var second = Score(questions, answers, seed: 77, shuffleQuestions: true, shuffleOptions: true);

        Assert.Equal(first.Score, second.Score);
        Assert.Equal(first.Questions.Select(q => q.Outcome).ToArray(), second.Questions.Select(q => q.Outcome).ToArray());
    }

    [Fact]
    public void A_test_with_no_questions_scores_zero_without_dividing_by_zero()
    {
        var card = Score([], []);

        Assert.Equal(0m, card.Score);
        Assert.Equal(0m, card.MaxScore);
        Assert.Equal(0m, card.Accuracy);
    }

    // ------------------------------------------------------------------ Shuffled papers

    [Fact]
    public void When_the_options_were_shuffled_the_student_is_marked_on_the_option_chosen_not_the_letter()
    {
        var question = Choice(1, correct: ["B"]);
        const long seed = 424242;

        // The student picks the shown letter that sits on the question's own B.
        var order = PaperShuffle.OptionOrder(seed, question.QuestionId, 4, shuffle: true);
        var shownPosition = Array.IndexOf(order, 1);
        var shownLetter = OptionKeys.ForPosition(shownPosition);

        var card = Score([question], [Answer(1, [shownLetter])], seed, shuffleOptions: true);

        Assert.Equal(QuestionOutcomes.Correct, card.Questions[0].Outcome);
        Assert.Equal(new[] { "B" }, card.Questions[0].SelectedKeys.ToArray());
    }

    [Fact]
    public void Every_shown_letter_maps_back_to_one_own_letter_and_only_the_right_one_scores()
    {
        var question = Choice(1, correct: ["C"]);
        const long seed = 99;

        var results = Letters
            .Select(shown => Score([question], [Answer(1, [shown])], seed, shuffleOptions: true).Questions[0])
            .ToList();

        Assert.Equal(1, results.Count(result => result.Outcome == QuestionOutcomes.Correct));
        Assert.Equal(Letters.OrderBy(letter => letter).ToArray(), results.Select(result => result.SelectedKeys.Single()).OrderBy(key => key).ToArray());
    }

    // ------------------------------------------------------------------ Answer any N

    [Fact]
    public void In_a_section_that_says_answer_any_two_only_the_first_two_answers_count()
    {
        ScoringQuestion[] questions = [Choice(1, limit: 2), Choice(2, limit: 2), Choice(3, limit: 2), Choice(4, limit: 2)];
        SavedAnswerRecord[] answers = [Answer(1, ["B"]), Answer(2, ["A"]), Answer(3, ["B"]), Answer(4, ["B"])];

        var card = Score(questions, answers);

        Assert.Equal(3m, card.Score);                       // +4 -1; the third and fourth are left out
        Assert.Equal(8m, card.MaxScore);                    // the two largest marks
        Assert.Equal(2, card.TotalQuestions);
        Assert.Equal(new[] { true, true, false, false }, card.Questions.Select(q => q.Counted).ToArray());
        Assert.Equal(0m, card.Questions[2].Marks);
        Assert.Equal(QuestionOutcomes.Skipped, card.Questions[2].Outcome);
    }

    [Fact]
    public void Answer_any_n_counts_the_first_answered_in_the_order_the_student_saw_them()
    {
        // Questions 1 and 2 are skipped, so the answered 3 and 4 are the first two answered whatever the order.
        ScoringQuestion[] questions = [Choice(1, limit: 2), Choice(2, limit: 2), Choice(3, limit: 2), Choice(4, limit: 2)];
        SavedAnswerRecord[] answers = [Answer(3, ["B"]), Answer(4, ["B"])];

        var card = Score(questions, answers);

        Assert.Equal(8m, card.Score);
        Assert.Equal(new[] { false, false, true, true }, card.Questions.Select(q => q.Counted).ToArray());
    }

    [Fact]
    public void Answer_any_n_fills_up_with_unanswered_questions_when_too_few_were_answered()
    {
        ScoringQuestion[] questions = [Choice(1, limit: 2, unattempted: -1), Choice(2, limit: 2, unattempted: -1), Choice(3, limit: 2, unattempted: -1)];
        SavedAnswerRecord[] answers = [Answer(2, ["B"])];

        var card = Score(questions, answers);

        Assert.Equal(2, card.TotalQuestions);
        Assert.Equal(3m, card.Score);                       // +4 for question 2, -1 for the first unanswered one
        Assert.Equal(new[] { true, true, false }, card.Questions.Select(q => q.Counted).ToArray());
    }

    [Fact]
    public void The_maximum_of_an_answer_any_n_section_is_the_n_largest_marks()
    {
        ScoringQuestion[] questions = [Choice(1, limit: 2, marks: 2), Choice(2, limit: 2, marks: 5), Choice(3, limit: 2, marks: 3)];

        var card = Score(questions, []);

        Assert.Equal(8m, card.MaxScore);
    }

    [Fact]
    public void A_limit_as_large_as_the_section_changes_nothing()
    {
        var card = Score([Choice(1, limit: 2), Choice(2, limit: 2)], [Answer(1, ["B"]), Answer(2, ["B"])]);

        Assert.Equal(8m, card.Score);
        Assert.All(card.Questions, question => Assert.True(question.Counted));
    }
}
