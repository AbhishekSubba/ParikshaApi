using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Pariksha.Domain.Content;

/// <summary>
/// Plain-text views of rich text (HTML written in the editor). Formulas are stored as
/// &lt;span data-latex="..."&gt;&lt;/span&gt;, the same as in the React app.
/// </summary>
public static partial class RichTextRules
{
    [GeneratedRegex("""<span[^>]*\sdata-latex="([^"]*)"[^>]*>\s*</span>""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FormulaPattern();

    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex SpacePattern();

    /// <summary>The words of some rich text, without tags. A formula is written out as its LaTeX.</summary>
    public static string ToPlainText(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return string.Empty;
        }

        var withFormulas = FormulaPattern().Replace(html, match => " " + WebUtility.HtmlDecode(match.Groups[1].Value) + " ");
        var withoutTags = TagPattern().Replace(withFormulas, " ");
        var decoded = WebUtility.HtmlDecode(withoutTags).Replace(' ', ' ');
        return SpacePattern().Replace(decoded, " ").Trim();
    }

    /// <summary>True when there is nothing to read. A formula alone counts as content.</summary>
    public static bool IsBlank(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return true;
        }

        return ToPlainText(html).Length == 0;
    }

    /// <summary>
    /// A fingerprint of a question stem, so the same question is not imported twice. Case and spacing
    /// do not matter. Returns an empty string for a blank stem.
    /// </summary>
    public static string StemHash(string stemText)
    {
        var normal = SpacePattern().Replace(stemText.ToLowerInvariant(), " ").Trim();
        if (normal.Length == 0)
        {
            return string.Empty;
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(normal)));
    }
}
