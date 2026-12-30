using Pariksha.Domain.Attempts;
using Pariksha.Domain.Content;
using Pariksha.Domain.Results;

namespace Pariksha.Domain.Tests.Results;

/// <summary>Scoring with the keys some official papers have: several accepted answers and dropped questions.</summary>
public class PastPaperKeyTests
{
    private static readonly Guid Section = Guid.Parse("00000000-0000-7000-8000-000000000c01");

    private static Guid Id(int number) => Guid.Parse($"00000000-0000-7000-8000-0000000003{number:00}");

    private static AlternateAnswer Keys(params string[] keys) => new(keys);

    private static ScoringQuestion Question(
        int number, string type, string[] correct, double? numeric = null, double? tolerance = null, decimal negative = 2, decimal? partial = 1,
        AlternateAnswer[]? alternates = null, bool toAll = false, int? limit = null) =>
        new(Id(number), Section, "Physics", 1, number, limit, type, 4, negative, 0, type == ScoredQuestionTypes.Multiple ? partial : null, numeric, tolerance,
            "Physics", "Optics", "hard", null, type == ScoredQuestionTypes.Numerical ? [] : ["A", "B", "C", "D"], correct.ToHashSet(), alternates, toAll);

    private static SavedAnswerRecord Answer(int number, string chosen = "", string typed = "") => new()
    {
        QuestionId = Id(number), SelectedKeys = chosen.Split(',', StringSplitOptions.RemoveEmptyEntries), NumericText = typed, Status = "answered", TimeSpentSeconds = 10,
    };

    private static ScoreCard Score(ScoringQuestion[] questions, params SavedAnswerRecord[] answers) => Scorer.Score(questions, answers, 1, false, false);

    [Theory]
    [InlineData("A,C", 4)]
    [InlineData("A,B,C", 4)]
    [InlineData("A", 1)]
    [InlineData("A,B", 2)]
    [InlineData("A,D", -2)]
    [InlineData("", 0)]
    public void With_two_accepted_sets_the_better_one_counts(string chosen, decimal marks)
    {
        var question = Question(1, ScoredQuestionTypes.Multiple, ["A", "C"], alternates: [Keys("A", "B", "C")]);

        Assert.Equal(marks, Score([question], Answer(1, chosen)).Score);
    }

    [Theory]
    [InlineData("B", 4)]
    [InlineData("D", 4)]
    [InlineData("A", -1)]
    [InlineData("B,D", -1)]
    public void A_single_answer_question_may_accept_either_of_two_options_but_not_both_at_once(string chosen, decimal marks)
    {
        var question = Question(1, ScoredQuestionTypes.Single, ["B"], negative: 1, alternates: [Keys("D")]);

        Assert.Equal(marks, Score([question], Answer(1, chosen)).Score);
    }

    [Theory]
    [InlineData("0.5", 4)]
    [InlineData("3.14", 4)]
    [InlineData("3.13", 4)]
    [InlineData("3.12", -1)]
    [InlineData("0.51", -1)]
    public void A_numerical_question_may_accept_two_numbers_each_with_its_own_tolerance(string typed, decimal marks)
    {
        var question = Question(1, ScoredQuestionTypes.Numerical, [], 0.5, 0, 1, alternates: [new AlternateAnswer([], 3.14, 0.01)]);

        Assert.Equal(marks, Score([question], Answer(1, typed: typed)).Score);
    }

    [Fact]
    public void Everyone_gets_the_marks_of_a_dropped_question()
    {
        ScoringQuestion[] paper =
        [
            Question(1, ScoredQuestionTypes.Single, ["B"], toAll: true), Question(2, ScoredQuestionTypes.Multiple, ["B"], toAll: true),
            Question(3, ScoredQuestionTypes.Numerical, [], 5, 0, toAll: true), Question(4, ScoredQuestionTypes.Single, ["B"], negative: 1),
        ];

        // Answered wrongly, or not answered at all: the same marks. The fourth question is an ordinary one.
        var wrong = Score(paper, Answer(1, "A"), Answer(2, "A,D"), Answer(3, typed: "99"), Answer(4, "A"));
        var empty = Score(paper);

        Assert.Equal(11m, wrong.Score);
        Assert.Equal(12m, empty.Score);
        Assert.Equal(16m, wrong.MaxScore);
        Assert.Equal(16m, empty.MaxScore);

        // Not answering is still not answering.
        Assert.Equal(0, empty.Attempted);
        Assert.All(empty.Questions, question => Assert.Equal(QuestionOutcomes.Skipped, question.Outcome));
    }

    [Fact]
    public void In_answer_any_N_a_dropped_question_counts_only_for_those_who_answered_it()
    {
        ScoringQuestion[] section =
        [
            Question(1, ScoredQuestionTypes.Numerical, [], 1, 0, 1, toAll: true, limit: 2), Question(2, ScoredQuestionTypes.Numerical, [], 2, 0, 1, limit: 2),
            Question(3, ScoredQuestionTypes.Numerical, [], 3, 0, 1, limit: 2),
        ];

        Assert.Equal(0m, Score(section).Score);
        Assert.Equal(4m, Score(section, Answer(1, typed: "77")).Score);
        Assert.Equal(8m, Score(section, Answer(2, typed: "2"), Answer(3, typed: "3")).Score);
        Assert.Equal(8m, Score(section, Answer(2, typed: "2")).MaxScore);
    }

    [Fact]
    public void The_key_reads_what_the_database_sends()
    {
        var row = new ResultKeyRow
        {
            Type = ScoredQuestionTypes.Single, MarksToAll = true, AlternateAnswers = """[{"keys": ["C", "A"]}, {"answer": 3.14, "tolerance": 0.01}]""",
            Options = """[{"key":"A","correct":true}]""",
        };

        var question = ScoringQuestion.From(row);

        Assert.True(question.MarksToAll);
        Assert.Equal(["C", "A"], question.Alternates![0].Keys);
        Assert.Equal(3.14, question.Alternates[1].Value);
        Assert.Equal("""[{"keys":["A","C"]},{"answer":3.14,"tolerance":0.01}]""", AlternateAnswers.ToJson(question.Alternates));
        Assert.Empty(ScoringQuestion.From(new ResultKeyRow()).Alternates!);
    }

    [Fact]
    public void Other_accepted_answers_and_dropping_are_part_of_the_answer_key()
    {
        AnswerKey Key(AlternateAnswer[]? alternates = null, bool toAll = false) => new("multiple", 4, 2, null, null, ["A", "B", "C"], ["A"], alternates, toAll);

        Assert.True(Key().SameAs(Key([])));
        Assert.True(Key([Keys("B", "C")]).SameAs(Key([Keys("C", "B")])));
        Assert.False(Key().SameAs(Key([Keys("B")])));
        Assert.False(Key([Keys("B")]).SameAs(Key([Keys("C")])));
        Assert.False(Key().SameAs(Key(toAll: true)));
    }
}
