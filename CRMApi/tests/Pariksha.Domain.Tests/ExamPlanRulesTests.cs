using Pariksha.Domain.Catalog;

namespace Pariksha.Domain.Tests;

public class ExamPlanRulesTests
{
    private static ExamPlanItem Exam(string code) => new() { ExamCode = code };

    private static (decimal, IReadOnlyList<ExamPlanItem>) Single(string code, decimal price) => (price, [Exam(code)]);

    [Theory]
    [InlineData(2, new[] { 2, 3 })]
    [InlineData(3, new[] { 1, 2, 2 })]
    [InlineData(5, new[] { 1, 1, 1, 1, 1 })]
    [InlineData(6, new[] { 0, 1, 1, 1, 1, 1 })]
    public void A_combo_shares_five_free_tests(int exams, int[] shares) =>
        Assert.Equal(shares, ExamPlanRules.SplitFreeTests(exams));

    [Fact]
    public void A_combo_saves_the_difference_from_its_cheapest_single_plans()
    {
        var saving = ExamPlanRules.Saving(80, [Exam("ssc-cgl"), Exam("ssc-chsl")], [Single("ssc-cgl", 60), Single("ssc-cgl", 50), Single("ssc-chsl", 50)]);

        Assert.Equal(20, saving);
    }

    [Fact]
    public void No_saving_is_shown_when_it_cannot_be_worked_out_or_there_is_none()
    {
        ExamPlanItem[] combo = [Exam("ssc-cgl"), Exam("ssc-chsl")];

        Assert.Null(ExamPlanRules.Saving(80, combo, [Single("ssc-cgl", 50)]));
        Assert.Null(ExamPlanRules.Saving(100, combo, [Single("ssc-cgl", 50), Single("ssc-chsl", 50)]));
        Assert.Null(ExamPlanRules.Saving(10, [Exam("ssc-cgl")], [Single("ssc-cgl", 50)]));
        Assert.Null(ExamPlanRules.Saving(10, [Exam("ssc-cgl"), new ExamPlanItem { SeriesId = Guid.NewGuid() }], [Single("ssc-cgl", 50)]));
    }
}
