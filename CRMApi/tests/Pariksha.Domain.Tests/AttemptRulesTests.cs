using Pariksha.Domain.Attempts;

namespace Pariksha.Domain.Tests;

public class AttemptRulesTests
{
    [Theory]
    [InlineData("student", true)]
    [InlineData("timeout", true)]
    [InlineData("tab-limit", true)]
    [InlineData("tab_limit", false)]
    [InlineData("Student", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_the_three_submit_reasons_are_valid(string? value, bool expected) =>
        Assert.Equal(expected, SubmitReasons.IsValid(value));

    [Theory]
    [InlineData("not-visited", true)]
    [InlineData("not-answered", true)]
    [InlineData("answered", true)]
    [InlineData("marked", true)]
    [InlineData("answered-marked", true)]
    [InlineData("answered_marked", false)]
    [InlineData("visited", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_the_five_palette_statuses_are_valid(string? value, bool expected) =>
        Assert.Equal(expected, PaletteStatuses.IsValid(value));

    [Theory]
    [InlineData("A", true)]
    [InlineData("F", true)]
    [InlineData("G", false)]
    [InlineData("a", false)]
    [InlineData("AB", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Option_keys_run_from_A_to_F(string? value, bool expected) =>
        Assert.Equal(expected, OptionKeys.IsValid(value));

    [Fact]
    public void A_position_and_its_letter_go_both_ways()
    {
        for (var position = 0; position < OptionKeys.MaxOptions; position++)
        {
            Assert.Equal(position, OptionKeys.PositionOf(OptionKeys.ForPosition(position)));
        }

        Assert.Equal("A", OptionKeys.ForPosition(0));
        Assert.Equal("F", OptionKeys.ForPosition(5));
        Assert.Equal(-1, OptionKeys.PositionOf("G"));
        Assert.Equal(-1, OptionKeys.PositionOf(null));
        Assert.Throws<ArgumentOutOfRangeException>(() => OptionKeys.ForPosition(6));
        Assert.Throws<ArgumentOutOfRangeException>(() => OptionKeys.ForPosition(-1));
    }

    [Theory]
    [InlineData("en", true)]
    [InlineData("hi", true)]
    [InlineData("fr", false)]
    [InlineData("EN", false)]
    [InlineData(null, false)]
    public void Tests_come_in_english_and_hindi(string? value, bool expected) =>
        Assert.Equal(expected, AttemptLanguages.IsValid(value));
}
