using Pariksha.Domain.Assessment;
using Pariksha.Domain.Content;

namespace Pariksha.Domain.Tests;

public class PaperTemplateTests
{
    private static readonly ExamPattern Advanced = ExamPatterns.Find("jee-advanced")!;

    private static PaperTemplate Paper(string code) => PaperTemplates.All.Single(paper => paper.Code == code);

    /// <summary>
    /// The numbers printed on each official paper: how many questions, the marks of the whole paper, and the "Maximum Marks" of
    /// each section of one subject.
    /// </summary>
    [Theory]
    [InlineData("jee-advanced-2016-1", 54, 186, "15 32 15")]
    [InlineData("jee-advanced-2016-2", 54, 186, "18 32 12")]
    [InlineData("jee-advanced-2017-1", 54, 183, "28 15 18")]
    [InlineData("jee-advanced-2017-2", 54, 183, "21 28 12")]
    [InlineData("jee-advanced-2018-1", 54, 180, "24 24 12")]
    [InlineData("jee-advanced-2018-2", 54, 180, "24 24 12")]
    [InlineData("jee-advanced-2019-1", 54, 186, "12 32 18")]
    [InlineData("jee-advanced-2019-2", 54, 186, "32 18 12")]
    [InlineData("jee-advanced-2020-1", 54, 198, "18 24 24")]
    [InlineData("jee-advanced-2020-2", 54, 198, "18 24 24")]
    [InlineData("jee-advanced-2021-1", 57, 180, "12 12 24 12")]
    [InlineData("jee-advanced-2021-2", 57, 180, "24 12 12 12")]
    [InlineData("jee-advanced-2022-1", 54, 180, "24 24 12")]
    [InlineData("jee-advanced-2022-2", 54, 180, "24 24 12")]
    [InlineData("jee-advanced-2023-1", 51, 180, "12 12 24 12")]
    [InlineData("jee-advanced-2023-2", 51, 180, "12 12 24 12")]
    [InlineData("jee-advanced-2024-1", 51, 180, "12 12 24 12")]
    [InlineData("jee-advanced-2024-2", 51, 180, "12 12 24 12")]
    [InlineData("jee-advanced-2025-1", 48, 180, "12 12 24 12")]
    [InlineData("jee-advanced-2025-2", 48, 180, "12 16 32")]
    [InlineData("jee-advanced-2026-1", 48, 180, "12 16 16 16")]
    [InlineData("jee-advanced-2026-2", 54, 180, "12 20 20 8")]
    [InlineData("jee-main-2019", 90, 360, "120")]
    [InlineData("jee-main-2021", 90, 300, "80 20")]
    [InlineData("jee-main-2024", 90, 300, "80 20")]
    public void Each_paper_adds_up_to_what_is_printed_on_it(string code, int questions, decimal marks, string sectionMarks)
    {
        var paper = Paper(code);

        Assert.Equal(questions, paper.TotalQuestions);
        Assert.Equal(marks, paper.TotalMarks);
        foreach (var subject in paper.Sections.GroupBy(section => section.Subject))
        {
            Assert.Equal(sectionMarks, string.Join(' ', subject.Select(section => (int)((section.MaxAttempt ?? section.QuestionCount) * section.Marking.Correct))));
        }
    }

    [Fact]
    public void Every_paper_fits_in_a_test_and_covers_the_subjects_of_its_exam()
    {
        Assert.Equal(25, PaperTemplates.All.Count);
        Assert.Equal(PaperTemplates.All.Count, PaperTemplates.All.Select(paper => paper.Code).Distinct().Count());
        Assert.All(PaperTemplates.All, paper =>
        {
            Assert.InRange(paper.Sections.Count, 1, TestLimits.MaxSections);
            Assert.Equal(paper.Sections.Count, paper.Sections.Select(section => section.Name).Distinct().Count());
            Assert.Equal(
                ExamPatterns.Find(paper.ExamCode)!.Sections.Select(section => section.Subject).Order(),
                paper.Sections.Select(section => section.Subject).Distinct().Order());
        });
    }

    [Theory]
    [InlineData("jee-main-2021", 0)]
    [InlineData("jee-main-2024", 1)]
    public void JEE_Main_counted_any_five_of_ten_numerical_answers(string code, int lost)
    {
        var numerical = Paper(code).Sections.Where(section => section.QuestionType == QuestionTypes.Numerical).ToList();

        Assert.Equal(3, numerical.Count);
        Assert.All(numerical, section => Assert.Equal((10, 5, new MarkingPattern(4, lost)), (section.QuestionCount, section.MaxAttempt, section.Marking)));
        Assert.True(PaperTemplates.HasLimit("jee-main", 5));
        Assert.False(PaperTemplates.HasLimit("jee-main", 6));
        Assert.False(PaperTemplates.HasLimit("jee-advanced", 5));
    }

    [Theory]
    [InlineData("jee-advanced-2018-1", 2)]
    [InlineData("jee-advanced-2019-1", 1)]
    [InlineData("jee-advanced-2019-2", 1)]
    [InlineData("jee-advanced-2024-1", 2)]
    [InlineData("jee-advanced-2026-1", 1)]
    [InlineData("jee-advanced-2026-2", 1)]
    public void A_wrong_choice_among_several_right_ones_lost_one_mark_in_some_years_and_two_in_others(string code, int lost)
    {
        Assert.All(
            Paper(code).Sections.Where(section => section.QuestionType == QuestionTypes.Multiple),
            section => Assert.Equal(new MarkingPattern(4, lost, 1), section.Marking));
    }

    [Fact]
    public void Marks_are_known_only_when_the_pattern_or_a_paper_uses_them()
    {
        Assert.True(SectionMarking.IsKnown(Advanced, new SectionRule(QuestionTypes.Numerical, new MarkingPattern(2, 0))));
        Assert.True(SectionMarking.IsKnown(Advanced, new SectionRule(QuestionTypes.Multiple, new MarkingPattern(4, 1, 1))));
        Assert.True(SectionMarking.IsKnown(Advanced, new SectionRule(QuestionTypes.Passage, new MarkingPattern(3, 0))));

        Assert.False(SectionMarking.IsKnown(Advanced, new SectionRule(QuestionTypes.Numerical, new MarkingPattern(10, 0))));
        Assert.False(SectionMarking.IsKnown(Advanced, new SectionRule(QuestionTypes.Multiple, new MarkingPattern(4, 2, 2))));

        // The marks of another exam.
        Assert.False(SectionMarking.IsKnown(ExamPatterns.Find("jee-main")!, new SectionRule(QuestionTypes.Numerical, new MarkingPattern(2, 0))));
    }

    [Fact]
    public void What_was_sent_comes_first_then_what_was_saved_then_the_pattern()
    {
        SectionRule[] sent = [new(QuestionTypes.Single, new MarkingPattern(3, 0))];
        SectionRule[] saved = [new(QuestionTypes.Numerical, new MarkingPattern(4, 0), -0.5m)];

        Assert.Equal(
            new[] { sent[0], sent[0] with { QuestionType = QuestionTypes.Passage } },
            SectionMarking.Rules(Advanced, sent, saved, []));
        Assert.Equal(saved, SectionMarking.Rules(Advanced, null, saved, []));
        Assert.Equal(Advanced.Marking.Count, SectionMarking.Rules(Advanced, null, [], []).Count);
    }

    [Fact]
    public void A_type_with_no_rule_is_marked_as_the_pattern_says()
    {
        SectionRule[] saved = [new(QuestionTypes.Numerical, new MarkingPattern(4, 0))];

        var rules = SectionMarking.Rules(Advanced, null, saved, [QuestionTypes.Single, QuestionTypes.Single]);

        Assert.Equal(2, rules.Count);
        Assert.Equal(new MarkingPattern(3, 1), rules[1].Marking);
    }

    [Fact]
    public void The_marks_of_a_section_are_those_of_its_questions()
    {
        var rules = SectionMarking.Rules(Advanced, null, [], []);

        // Two singles at 3 and one numerical at 4. The pattern's ratio would say 11.
        Assert.Equal(10m, SectionMarking.MarksFor(Advanced, 3, [QuestionTypes.Single, QuestionTypes.Single, QuestionTypes.Numerical], rules));
    }
}
