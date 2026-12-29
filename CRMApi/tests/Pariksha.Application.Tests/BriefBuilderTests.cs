using Pariksha.Application.Attempts;
using static Pariksha.Application.Tests.AttemptTestData;

namespace Pariksha.Application.Tests;

public sealed class BriefBuilderTests
{
    [Fact]
    public void One_line_for_each_way_a_type_is_marked_and_the_wrong_answer_is_zero_or_negative()
    {
        var lines = BriefBuilder.MarkingLines(
        [
            Marking("single", 4, 1, order: 1),
            Marking("single", 4, 1, order: 2),
            Marking("numerical", 4, 0, order: 3),
            Marking("multiple", 4, 2, partial: 1, order: 4),
        ]);

        Assert.Equal(3, lines.Count);
        Assert.Equal(new[] { "single", "multiple", "numerical" }, lines.Select(line => line.Type).ToArray());
        Assert.Equal(-1, lines[0].Wrong);
        Assert.Equal(-2, lines[1].Wrong);
        Assert.Equal(1m, lines[1].PartialPerOption!.Value);
        Assert.Equal(0, lines[2].Wrong);
        Assert.Null(lines[2].PartialPerOption);
    }

    [Fact]
    public void A_type_marked_differently_in_two_sections_gets_two_lines_with_the_higher_marks_first()
    {
        var lines = BriefBuilder.MarkingLines(
        [
            Marking("single", 1, 0.25m),
            Marking("single", 4, 1),
        ]);

        Assert.Equal(2, lines.Count);
        Assert.Equal(4, lines[0].Correct);
        Assert.Equal(1, lines[1].Correct);
        Assert.Equal(-0.25m, lines[1].Wrong);
    }

    [Fact]
    public void A_test_with_no_questions_has_no_lines()
    {
        Assert.Empty(BriefBuilder.MarkingLines([]));
    }
}
