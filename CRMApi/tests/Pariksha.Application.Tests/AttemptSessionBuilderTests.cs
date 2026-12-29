using System.Text.Json;
using Pariksha.Application.Attempts;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Attempts;
using static Pariksha.Application.Tests.AssessmentTestData;
using static Pariksha.Application.Tests.AttemptTestData;

namespace Pariksha.Application.Tests;

public sealed class AttemptSessionBuilderTests
{
    private static AttemptSessionDto Build(AttemptRecord? attempt = null, IReadOnlyList<SavedAnswerRecord>? saved = null) =>
        AttemptSessionBuilder.Build(attempt ?? Attempt(), Paper(), saved ?? [], Now);

    [Fact]
    public void Without_shuffling_the_paper_is_in_the_authors_order_and_numbered_from_one()
    {
        var session = Build();

        Assert.Equal(Enumerable.Range(1, 6).Select(QuestionId).ToArray(), session.Questions.Select(question => question.Id).ToArray());
        Assert.Equal(Enumerable.Range(1, 6).ToArray(), session.Questions.Select(question => question.Number).ToArray());
    }

    [Fact]
    public void Sections_list_their_questions_in_the_order_shown()
    {
        var session = Build();

        Assert.Equal(2, session.Sections.Count);
        Assert.Equal(SectionOne, session.Sections[0].Id);
        Assert.Equal("Physics", session.Sections[0].Name);
        Assert.Equal(new[] { QuestionId(1), QuestionId(2), QuestionId(3) }, session.Sections[0].QuestionIds.ToArray());
        Assert.Equal("Chemistry", session.Sections[1].Name);
        Assert.Equal(new[] { QuestionId(4), QuestionId(5), QuestionId(6) }, session.Sections[1].QuestionIds.ToArray());
    }

    [Fact]
    public void Options_are_lettered_from_the_top_and_keep_the_authors_order_when_not_shuffled()
    {
        var question = Build().Questions[0];

        Assert.Equal(new[] { "A", "B", "C", "D" }, question.Options.Select(option => option.Key).ToArray());
        Assert.Equal(new[] { "q1-A", "q1-B", "q1-C", "q1-D" }, question.Options.Select(option => option.Text.Html).ToArray());
    }

    [Fact]
    public void A_numerical_question_has_no_options()
    {
        var numerical = Build().Questions.Single(question => question.Type == "numerical");

        Assert.Empty(numerical.Options);
    }

    [Fact]
    public void Shuffled_options_are_lettered_A_to_D_from_the_top_and_follow_the_seeded_order()
    {
        for (var seed = 1L; seed <= 10; seed++)
        {
            var session = Build(Attempt(shuffleOptions: true, seed: seed));

            foreach (var question in session.Questions.Where(question => question.Type != "numerical"))
            {
                var order = PaperShuffle.OptionOrder(seed, question.Id, 4, shuffle: true);
                var number = Array.FindIndex(Enumerable.Range(1, 6).Select(QuestionId).ToArray(), id => id == question.Id) + 1;

                Assert.Equal(new[] { "A", "B", "C", "D" }, question.Options.Select(option => option.Key).ToArray());
                Assert.Equal(
                    order.Select(position => $"q{number}-{(char)('A' + position)}").ToArray(),
                    question.Options.Select(option => option.Text.Html).ToArray());
            }
        }
    }

    [Fact]
    public void Shuffled_questions_stay_in_their_section_and_a_passage_stays_together()
    {
        for (var seed = 1L; seed <= 20; seed++)
        {
            var session = Build(Attempt(shuffleQuestions: true, seed: seed));

            Assert.Equal(6, session.Questions.Count);
            Assert.All(session.Questions.Take(3), question => Assert.Equal(SectionOne, question.SectionId));
            Assert.All(session.Questions.Skip(3), question => Assert.Equal(SectionTwo, question.SectionId));
            Assert.Equal(Enumerable.Range(1, 6).ToArray(), session.Questions.Select(question => question.Number).ToArray());

            var ids = session.Questions.Select(question => question.Id).ToList();
            Assert.Equal(1, ids.IndexOf(QuestionId(5)) - ids.IndexOf(QuestionId(4)));
            Assert.Equal(ids.Skip(3).ToArray(), session.Sections[1].QuestionIds.ToArray());
        }
    }

    [Fact]
    public void The_same_attempt_always_gets_the_same_paper()
    {
        var first = Build(Attempt(shuffleQuestions: true, shuffleOptions: true, seed: 777));
        var second = Build(Attempt(shuffleQuestions: true, shuffleOptions: true, seed: 777));

        Assert.Equal(JsonSerializer.Serialize(first.Questions), JsonSerializer.Serialize(second.Questions));
    }

    [Fact]
    public void Marks_come_across_with_the_wrong_answer_as_zero_or_negative()
    {
        var questions = Build().Questions.ToDictionary(question => question.Id);

        Assert.Equal(4, questions[QuestionId(1)].Marking.Correct);
        Assert.Equal(-1, questions[QuestionId(1)].Marking.Wrong);
        Assert.Null(questions[QuestionId(1)].Marking.PartialPerOption);
        Assert.Equal(-2, questions[QuestionId(2)].Marking.Wrong);
        Assert.Equal(1m, questions[QuestionId(2)].Marking.PartialPerOption!.Value);
        Assert.Equal(0, questions[QuestionId(3)].Marking.Wrong);
        Assert.Equal(3, questions[QuestionId(4)].Marking.Correct);
    }

    [Fact]
    public void A_passage_is_sent_once_and_each_of_its_questions_points_at_it()
    {
        var session = Build();

        var passage = Assert.Single(session.Passages);
        Assert.Equal(PassageId, passage.Id);
        Assert.Equal("The passage", passage.Title);
        Assert.Equal("<p>Read this first</p>", passage.Body.Html);
        Assert.Equal(PassageId, session.Questions.Single(question => question.Id == QuestionId(4)).PassageId);
        Assert.Equal(PassageId, session.Questions.Single(question => question.Id == QuestionId(5)).PassageId);
        Assert.Null(session.Questions.Single(question => question.Id == QuestionId(1)).PassageId);
    }

    [Fact]
    public void A_figure_is_sent_only_for_a_question_that_has_one()
    {
        var questions = Build().Questions.ToDictionary(question => question.Id);

        Assert.Null(questions[QuestionId(1)].Figure);
        Assert.Equal("https://example.in/figure.png", questions[QuestionId(6)].Figure!.Src);
        Assert.Equal("A figure", questions[QuestionId(6)].Figure!.Alt);
    }

    [Fact]
    public void The_session_carries_the_clock_the_deadline_and_the_test_rules()
    {
        var attempt = Attempt(language: "hi");

        var session = AttemptSessionBuilder.Build(attempt, Paper(), [], Now);

        Assert.Equal(AttemptId, session.AttemptId);
        Assert.Equal(TestId, session.TestId);
        Assert.Equal("JEE Main 2027 · Full Test 01", session.TestName);
        Assert.Equal("JEE Main 2027 Test Series", session.SeriesLabel);
        Assert.Equal(attempt.StartedAt, session.StartedAt);
        Assert.Equal(attempt.DeadlineAt, session.DeadlineAt);
        Assert.Equal(Now, session.ServerNow);
        Assert.Equal(180, session.DurationMinutes);
        Assert.Equal("hi", session.Language);
        Assert.Equal(1, session.TabSwitchCount);
        Assert.True(session.WarnOnTabSwitch);
        Assert.Equal(3, session.TabSwitchLimit);
        Assert.All(session.Questions, question => Assert.Equal("en", question.Language));
    }

    [Fact]
    public void Saved_answers_come_back_as_the_student_saved_them_and_strangers_are_dropped()
    {
        var saved = new List<SavedAnswerRecord>
        {
            new() { QuestionId = QuestionId(1), SelectedKeys = ["C"], Status = "answered", TimeSpentSeconds = 42 },
            new() { QuestionId = QuestionId(3), NumericText = "2.50", Status = "answered-marked", TimeSpentSeconds = 7 },
            new() { QuestionId = Guid.NewGuid(), SelectedKeys = ["A"], Status = "answered" },
        };

        var answers = Build(saved: saved).Answers;

        Assert.Equal(2, answers.Count);
        Assert.Equal(new[] { "C" }, answers.Single(answer => answer.QuestionId == QuestionId(1)).SelectedKeys.ToArray());
        Assert.Equal(42, answers.Single(answer => answer.QuestionId == QuestionId(1)).TimeSpentSeconds);
        Assert.Equal("2.50", answers.Single(answer => answer.QuestionId == QuestionId(3)).NumericText);
        Assert.Equal("answered-marked", answers.Single(answer => answer.QuestionId == QuestionId(3)).Status);
    }

    [Fact]
    public void Nothing_that_gives_the_answer_away_is_in_the_json()
    {
        var json = JsonSerializer.Serialize(
            Build(Attempt(shuffleQuestions: true, shuffleOptions: true)),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        foreach (var forbidden in new[] { "isCorrect", "solution", "numericAnswer", "tolerance", "answerKey", "correctKeys", "correctOption" })
        {
            Assert.DoesNotContain(forbidden, json, StringComparison.OrdinalIgnoreCase);
        }
    }
}
