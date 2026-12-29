using Pariksha.Domain.Attempts;
using Pariksha.Domain.Results;

namespace Pariksha.Domain.Tests.Results;

public class DayStreakTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);

    [Fact]
    public void A_student_with_no_tests_has_no_streak()
    {
        Assert.Equal(0, DayStreak.Count([], Today));
    }

    [Fact]
    public void Consecutive_days_up_to_today_are_counted()
    {
        Assert.Equal(3, DayStreak.Count([Today, Today.AddDays(-1), Today.AddDays(-2)], Today));
    }

    [Fact]
    public void The_streak_survives_until_a_whole_day_has_passed_without_a_test()
    {
        Assert.Equal(2, DayStreak.Count([Today.AddDays(-1), Today.AddDays(-2)], Today));
    }

    [Fact]
    public void A_gap_ends_the_streak()
    {
        Assert.Equal(1, DayStreak.Count([Today, Today.AddDays(-2), Today.AddDays(-3)], Today));
    }

    [Fact]
    public void Two_days_ago_with_nothing_since_means_no_streak()
    {
        Assert.Equal(0, DayStreak.Count([Today.AddDays(-2)], Today));
    }

    [Fact]
    public void The_same_day_twice_counts_once()
    {
        Assert.Equal(1, DayStreak.Count([Today, Today], Today));
    }

    [Fact]
    public void A_moment_late_at_night_in_utc_is_already_the_next_day_in_india()
    {
        // 19:00 UTC on the 4th is 00:30 on the 5th in India.
        var moment = new DateTimeOffset(2026, 12, 4, 19, 0, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 12, 5), IndiaTime.Today(moment));
        Assert.Equal(new DateOnly(2026, 12, 4), IndiaTime.DayOf(moment.AddMinutes(-31)));
    }
}

public class LeaderboardNamesTests
{
    [Theory]
    [InlineData("Rahul Deshmukh", "R. D.")]
    [InlineData("rahul", "R.")]
    [InlineData("  Anita   Kumari  Singh  ", "A. K. S.")]
    [InlineData("Ravi Kumar Singh Rathore", "R. K. S.")]
    [InlineData("", "Student")]
    [InlineData("   ", "Student")]
    [InlineData("123 456", "Student")]
    public void A_name_becomes_initials(string name, string expected)
    {
        Assert.Equal(expected, LeaderboardNames.Initials(name));
    }

    [Fact]
    public void A_student_who_agreed_or_is_looking_at_their_own_row_sees_the_full_name()
    {
        Assert.Equal("Rahul Deshmukh", LeaderboardNames.Display("Rahul  Deshmukh", showName: true, isYou: false));
        Assert.Equal("Rahul Deshmukh", LeaderboardNames.Display("Rahul Deshmukh", showName: false, isYou: true));
    }

    [Fact]
    public void Everyone_else_is_shown_as_initials()
    {
        Assert.Equal("R. D.", LeaderboardNames.Display("Rahul Deshmukh", showName: false, isYou: false));
    }

    [Fact]
    public void An_empty_name_is_still_given_a_label()
    {
        Assert.Equal("Student", LeaderboardNames.Display("", showName: true, isYou: false));
    }
}

public class TopicInsightsTests
{
    private static IEnumerable<(string Subject, string Topic, bool Correct)> Topic(string name, int correct, int wrong) =>
        Enumerable.Repeat(("Physics", name, true), correct).Concat(Enumerable.Repeat(("Physics", name, false), wrong));

    [Fact]
    public void Questions_are_grouped_by_subject_and_topic_with_accuracy_to_one_decimal()
    {
        var topics = TopicInsights.Group(Topic("Optics", 5, 3).Concat(Topic("Waves", 1, 0)));

        var optics = Assert.Single(topics, topic => topic.Topic == "Optics");
        Assert.Equal(5, optics.Correct);
        Assert.Equal(8, optics.Total);
        Assert.Equal(62.5m, optics.Accuracy);
        Assert.Equal(2, topics.Count);
    }

    [Fact]
    public void The_same_topic_name_in_two_subjects_stays_apart()
    {
        var topics = TopicInsights.Group(
            [("Physics", "Waves", true), ("Chemistry", "Waves", false)]);

        Assert.Equal(2, topics.Count);
    }

    [Fact]
    public void Strengths_start_at_75_and_come_best_first()
    {
        var topics = TopicInsights.Group(Topic("A", 3, 1).Concat(Topic("B", 4, 0)).Concat(Topic("C", 2, 2)));

        var strongest = TopicInsights.Strongest(topics);

        Assert.Equal(new[] { "B", "A" }, strongest.Select(topic => topic.Topic).ToArray());
    }

    [Fact]
    public void Weak_topics_are_60_or_below_and_come_worst_first()
    {
        var topics = TopicInsights.Group(Topic("A", 3, 2).Concat(Topic("B", 0, 4)).Concat(Topic("C", 4, 0)));

        var weakest = TopicInsights.Weakest(topics);

        Assert.Equal(new[] { "B", "A" }, weakest.Select(topic => topic.Topic).ToArray());
    }

    [Fact]
    public void At_most_three_are_named()
    {
        var topics = TopicInsights.Group(Topic("A", 4, 0).Concat(Topic("B", 4, 0)).Concat(Topic("C", 4, 0)).Concat(Topic("D", 4, 0)));

        Assert.Equal(3, TopicInsights.Strongest(topics).Count);
    }

    [Fact]
    public void A_topic_with_one_question_is_never_named_and_one_with_two_comes_after_solid_ones()
    {
        var topics = TopicInsights.Group(Topic("Lucky", 1, 0).Concat(Topic("Pair", 2, 0)).Concat(Topic("Solid", 3, 0)));

        var strongest = TopicInsights.Strongest(topics);

        Assert.Equal(new[] { "Solid", "Pair" }, strongest.Select(topic => topic.Topic).ToArray());
    }
}

public class ScoreBandsTests
{
    [Theory]
    [InlineData(300, 30)]
    [InlineData(120, 12)]
    [InlineData(25, 3)]
    [InlineData(5, 1)]
    [InlineData(0, 1)]
    public void The_width_is_a_tenth_of_the_marks_rounded_up(int total, int width)
    {
        Assert.Equal((decimal)width, ScoreBands.Width(total));
    }

    [Fact]
    public void A_normal_test_has_ten_bands_from_zero()
    {
        var bands = ScoreBands.Build(300, 12, 270);

        Assert.Equal(10, bands.Count);
        Assert.Equal(0m, bands[0].From);
        Assert.Equal(30m, bands[0].To);
        Assert.Equal(300m, bands[^1].To);
    }

    [Fact]
    public void When_someone_lost_marks_overall_the_first_band_starts_below_zero()
    {
        var width = ScoreBands.Width(300);
        var origin = ScoreBands.Origin(-12, width);
        var bands = ScoreBands.Build(300, -12, 270);

        Assert.Equal(-30m, origin);
        Assert.Equal(-30m, bands[0].From);
        Assert.Equal(11, bands.Count);
    }

    [Fact]
    public void A_score_on_the_top_edge_belongs_to_the_last_band()
    {
        Assert.Equal(9, ScoreBands.IndexOf(300, 0, 30, 10));
        Assert.Equal(0, ScoreBands.IndexOf(0, 0, 30, 10));
        Assert.Equal(1, ScoreBands.IndexOf(30, 0, 30, 10));
    }

    [Fact]
    public void A_score_below_the_first_band_is_put_in_the_first()
    {
        Assert.Equal(0, ScoreBands.IndexOf(-50, 0, 30, 10));
    }
}

public class ReviewLettersTests
{
    private static readonly Guid QuestionId = Guid.Parse("00000000-0000-7000-8000-000000000d01");
    private static readonly string[] Own = ["A", "B", "C", "D"];

    [Fact]
    public void Without_shuffling_the_letters_are_the_same()
    {
        var shown = ReviewLetters.ToShown(5, QuestionId, Own, shuffleOptions: false, ["C", "A"]);

        Assert.Equal(new[] { "A", "C" }, shown.ToArray());
    }

    [Fact]
    public void With_shuffling_the_letters_are_the_ones_the_student_saw()
    {
        const long seed = 31337;
        var order = PaperShuffle.OptionOrder(seed, QuestionId, 4, shuffle: true);

        var shown = ReviewLetters.ToShown(seed, QuestionId, Own, shuffleOptions: true, ["B"]);

        // Own option B has index 1: it was shown at the position where the order holds 1.
        Assert.Equal(new[] { OptionKeys.ForPosition(Array.IndexOf(order, 1)) }, shown.ToArray());
    }

    [Fact]
    public void A_letter_the_question_does_not_have_is_left_out()
    {
        var shown = ReviewLetters.ToShown(5, QuestionId, Own, shuffleOptions: false, ["Z", "B"]);

        Assert.Equal(new[] { "B" }, shown.ToArray());
    }

    [Fact]
    public void Scoring_and_reviewing_agree_for_every_option()
    {
        const long seed = 2718;
        foreach (var shownKey in new[] { "A", "B", "C", "D" })
        {
            var own = PaperShuffle.RealKey(seed, QuestionId, Own, shuffle: true, shownKey);
            var back = ReviewLetters.ToShown(seed, QuestionId, Own, shuffleOptions: true, [own!]);

            Assert.Equal(new[] { shownKey }, back.ToArray());
        }
    }
}
