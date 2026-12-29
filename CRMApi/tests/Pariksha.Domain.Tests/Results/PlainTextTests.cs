using Pariksha.Domain.Results;

namespace Pariksha.Domain.Tests.Results;

public class PlainTextTests
{
    [Fact]
    public void Tags_are_removed_and_entities_are_read()
    {
        Assert.Equal("Speed is 5 m/s & rising", PlainText.FromHtml("<p>Speed is <b>5</b> m/s &amp; rising</p>"));
    }

    [Fact]
    public void Paragraphs_and_breaks_become_spaces_and_extra_spaces_collapse()
    {
        Assert.Equal("One Two Three", PlainText.FromHtml("<p>One</p><p>Two<br/>Three</p>"));
    }

    [Fact]
    public void Nothing_in_gives_nothing_out()
    {
        Assert.Equal(string.Empty, PlainText.FromHtml(null));
        Assert.Equal(string.Empty, PlainText.FromHtml(""));
    }

    [Fact]
    public void A_formula_keeps_its_text_so_a_preview_is_not_empty()
    {
        var text = PlainText.FromHtml("<p>Find <span data-latex=\"x^2\">x²</span> now</p>");

        Assert.Contains("x^2", text);
        Assert.StartsWith("Find", text);
    }

    [Fact]
    public void A_long_text_is_cut_on_a_word_edge_when_there_is_one()
    {
        var preview = PlainText.Preview("alpha beta gamma delta epsilon", 18);

        Assert.Equal("alpha beta gamma…", preview);
    }

    [Fact]
    public void A_short_text_is_not_cut()
    {
        Assert.Equal("Short", PlainText.Preview("Short", 20));
    }

    [Fact]
    public void A_long_text_is_cut_to_the_length_and_an_ellipsis_is_added()
    {
        var preview = PlainText.Preview(new string('a', 50), 20);

        Assert.Equal(21, preview.Length);
        Assert.EndsWith("…", preview);
    }
}
