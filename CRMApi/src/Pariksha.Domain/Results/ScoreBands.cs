namespace Pariksha.Domain.Results;

/// <summary>One bar of the score chart. A band holds from <c>From</c> up to, not including, <c>To</c>, except the last, which includes its top.</summary>
public sealed record ScoreBand(decimal From, decimal To);

/// <summary>
/// Splits the marks of a test into equal bands for the score chart: ten for a normal test, starting at zero, or lower
/// when a student lost marks overall. The database counts students for a band number; this gives the bands their edges
/// and puts the empty ones back.
/// </summary>
public static class ScoreBands
{
    public const int Target = 10;

    /// <summary>The width of a band: a tenth of the marks, rounded up to a whole mark, never less than 1.</summary>
    public static decimal Width(decimal totalMarks) => Math.Max(1m, Math.Ceiling(Math.Max(totalMarks, 0) / Target));

    /// <summary>Where the first band starts: zero, or the multiple of the width at or below the lowest score when that is below zero.</summary>
    public static decimal Origin(decimal lowestScore, decimal width) => lowestScore < 0 ? Math.Floor(lowestScore / width) * width : 0m;

    public static IReadOnlyList<ScoreBand> Build(decimal totalMarks, decimal lowestScore, decimal highestScore)
    {
        var width = Width(totalMarks);
        var origin = Origin(lowestScore, width);
        var top = Math.Max(Math.Max(totalMarks, highestScore), origin + width);
        var count = (int)Math.Ceiling((top - origin) / width);

        var bands = new List<ScoreBand>(count);
        for (var i = 0; i < count; i++)
        {
            var from = origin + i * width;
            bands.Add(new ScoreBand(from, Math.Min(from + width, top)));
        }

        return bands;
    }

    /// <summary>The band a score falls in. A score on the top edge belongs to the last band.</summary>
    public static int IndexOf(decimal score, decimal origin, decimal width, int bandCount) =>
        Math.Clamp((int)Math.Floor((score - origin) / width), 0, bandCount - 1);
}
