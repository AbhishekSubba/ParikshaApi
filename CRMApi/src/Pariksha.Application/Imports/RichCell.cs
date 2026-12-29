using System.Text;
using System.Text.RegularExpressions;

namespace Pariksha.Application.Imports;

/// <summary>
/// Turns the text of a spreadsheet cell into rich text. A formula is written between dollar signs,
/// for example $\frac{1}{2}mv^2$, and is stored the way the editor stores it: a span with data-latex.
/// The HTML is built here from escaped text, so it is safe without a second pass.
/// </summary>
public static partial class RichCell
{
    public sealed record Converted(string Html, string? Problem);

    [GeneratedRegex(@"\\[a-zA-Z]+", RegexOptions.CultureInvariant)]
    private static partial Regex CommandPattern();

    public static Converted FromCell(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return new Converted(string.Empty, null);
        }

        var parts = text.Split('$');
        if (parts.Length % 2 == 0)
        {
            return new Converted(string.Empty, "A formula starts with $ but does not end with one");
        }

        var output = new StringBuilder();
        for (var index = 0; index < parts.Length; index++)
        {
            var part = parts[index];
            if (index % 2 == 1)
            {
                var problem = BracesProblem(part);
                if (problem is not null)
                {
                    return new Converted(string.Empty, $"Formula is not valid LaTeX: {problem}");
                }

                output.Append(Formula(part));
            }
            else
            {
                output.Append(EscapeText(part));
            }
        }

        return new Converted(output.Length > 0 ? $"<p>{output}</p>" : string.Empty, null);
    }

    /// <summary>What to tell the person to do about a problem that FromCell reported.</summary>
    public static string FixFor(string problem) =>
        problem.Contains("brace", StringComparison.Ordinal) ? "Add the missing closing brace." : "Add the closing $ sign.";

    /// <summary>A formula that does not close its braces, found by reading it left to right. Null when it is fine.</summary>
    public static string? BracesProblem(string latex)
    {
        var open = new List<int>();
        for (var i = 0; i < latex.Length; i++)
        {
            var c = latex[i];
            if (c == '\\')
            {
                i++;
            }
            else if (c == '{')
            {
                open.Add(i);
            }
            else if (c == '}')
            {
                if (open.Count == 0)
                {
                    return "a closing brace has no opening brace";
                }

                open.RemoveAt(open.Count - 1);
            }
        }

        if (open.Count == 0)
        {
            return null;
        }

        var commands = CommandPattern().Matches(latex[..open[^1]]);
        return commands.Count > 0 ? $"a brace is not closed after {commands[^1].Value}" : "a brace is not closed";
    }

    private static string Formula(string latex)
    {
        var safe = latex.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal);
        return $"<span data-latex=\"{safe}\"></span>";
    }

    private static string EscapeText(string text) =>
        text.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Replace("\n", "<br>", StringComparison.Ordinal);
}
