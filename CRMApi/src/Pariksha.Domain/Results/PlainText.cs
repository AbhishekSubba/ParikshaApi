using System.Net;
using System.Text.RegularExpressions;

namespace Pariksha.Domain.Results;

/// <summary>Turns the sanitised HTML of a question into plain text, for the places that cannot show markup (a saved-question card).</summary>
public static partial class PlainText
{
    /// <summary>
    /// Maths is stored as &lt;span data-latex="..."&gt;, so the formula's own text is kept. Paragraph and list ends become a space,
    /// every other tag disappears, and the entities (&amp;amp;, &amp;lt;) are read.
    /// </summary>
    public static string FromHtml(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var text = Latex().Replace(html, match => " " + WebUtility.HtmlDecode(match.Groups[1].Value) + " ");
        text = BlockEnd().Replace(text, " ");
        text = AnyTag().Replace(text, string.Empty);
        text = WebUtility.HtmlDecode(text);

        return Spaces().Replace(text, " ").Trim();
    }

    /// <summary>Cuts to a length on a word edge and adds an ellipsis, for a preview.</summary>
    public static string Preview(string? text, int maxLength)
    {
        var value = (text ?? string.Empty).Trim();
        if (value.Length <= maxLength)
        {
            return value;
        }

        var cut = value[..maxLength];
        var space = cut.LastIndexOf(' ');
        if (space > maxLength / 2)
        {
            cut = cut[..space];
        }

        return cut.TrimEnd(' ', ',', ';', ':', '.') + "…";
    }

    [GeneratedRegex("<span[^>]*\\bdata-latex=\"([^\"]*)\"[^>]*>.*?</span>", RegexOptions.IgnoreCase | RegexOptions.Singleline, matchTimeoutMilliseconds: 250)]
    private static partial Regex Latex();

    [GeneratedRegex("<br\\s*/?>|</(p|div|li|tr|h[1-6])\\s*>", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 250)]
    private static partial Regex BlockEnd();

    [GeneratedRegex("<[^>]*>", RegexOptions.Singleline, matchTimeoutMilliseconds: 250)]
    private static partial Regex AnyTag();

    [GeneratedRegex("\\s+", RegexOptions.None, matchTimeoutMilliseconds: 250)]
    private static partial Regex Spaces();
}
