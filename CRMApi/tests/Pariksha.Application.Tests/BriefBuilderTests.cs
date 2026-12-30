using Pariksha.Application.Attempts;
using Pariksha.Domain.Attempts;
using static Pariksha.Application.Tests.AttemptTestData;

namespace Pariksha.Application.Tests;

public sealed class BriefBuilderTests
{
    private static readonly Guid SecondSection = Guid.NewGuid();

    private static readonly BriefSectionRecord[] Sections =
    [
        new() { Id = SectionOne, Name = "Physics · Section 1", DisplayOrder = 1, QuestionCount = 4 },
        new() { Id = SecondSection, Name = "Physics · Section 2", DisplayOrder = 2, QuestionCount = 4 },
    ];

    [Fact]
    public void One_line_for_each_way_a_type_is_marked_and_the_wrong_answer_is_zero_or_negative()
    {
        var lines = BriefBuilder.MarkingLines(
        [
            Marking("single", 4, 1, order: 1),
            Marking("single", 4, 1, order: 2),
            Marking("numerical", 4, 0, order: 3),
            Marking("multiple", 4, 2, partial: 1, order: 4),
        ], Sections);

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
            Marking("single", 4, 1, section: SecondSection),
            Marking("numerical", 4, 0),
        ], Sections);

        Assert.Equal(3, lines.Count);
        Assert.Equal(4, lines[0].Correct);
        Assert.Equal(1, lines[1].Correct);
        Assert.Equal(-0.25m, lines[1].Wrong);

        // Two lines for one type have to say which sections they are about. The only line of a type does not.
        Assert.Equal(new[] { "Physics · Section 2" }, lines[0].Sections);
        Assert.Equal(new[] { "Physics · Section 1" }, lines[1].Sections);
        Assert.Null(lines[2].Sections);
    }

    [Fact]
    public void A_test_with_no_questions_has_no_lines()
    {
        Assert.Empty(BriefBuilder.MarkingLines([], []));
    }
}
