using System.Globalization;

namespace Pariksha.Domain.Catalog;

/// <summary>Words about a series that the card and the page show.</summary>
public static class SeriesText
{
    /// <summary>
    /// "25 full tests and 60 chapter tests", "1 full test", or "No tests yet". Three kinds read "a, b and c".
    /// </summary>
    public static string TestSummary(int full, int chapter, int sectional)
    {
        var parts = new List<string>();
        Add(parts, full, "full");
        Add(parts, chapter, "chapter");
        Add(parts, sectional, "sectional");

        return parts.Count switch
        {
            0 => "No tests yet",
            1 => parts[0],
            _ => $"{string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}",
        };
    }

    public static string DefaultTagline(string examShortName) => $"Practice papers in the {examShortName} pattern.";

    public static string[] DefaultFeatures(string examShortName) =>
    [
        $"Papers in the {examShortName} pattern",
        "Rank and percentile after every test",
        "Written solution for every question",
    ];

    private static void Add(List<string> parts, int count, string kind)
    {
        if (count > 0)
        {
            parts.Add($"{count.ToString("N0", CultureInfo.InvariantCulture)} {kind} {(count == 1 ? "test" : "tests")}");
        }
    }
}
