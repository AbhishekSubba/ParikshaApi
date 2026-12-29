namespace Pariksha.Application.Imports;

/// <summary>Finds the word a person most likely meant, for a sheet that has "Pysics" instead of "Physics".</summary>
public static class DidYouMean
{
    /// <summary>The option that is most like what was typed, or null when nothing is close.</summary>
    public static string? Find(string typed, IEnumerable<string> options)
    {
        var wanted = typed.Trim().ToLowerInvariant();
        if (wanted.Length == 0)
        {
            return null;
        }

        string? best = null;
        var bestScore = -1;
        foreach (var option in options)
        {
            var lower = option.ToLowerInvariant();
            var shared = CommonPrefix(wanted, lower);
            var close = Distance(wanted, lower) <= 2
                || (shared >= 4 && shared >= Math.Min(wanted.Length, lower.Length) * 0.6);
            if (close && (best is null || shared > bestScore))
            {
                best = option;
                bestScore = shared;
            }
        }

        return best;
    }

    private static int CommonPrefix(string a, string b)
    {
        var n = 0;
        while (n < a.Length && n < b.Length && a[n] == b[n])
        {
            n++;
        }

        return n;
    }

    /// <summary>The number of single-letter changes between two words.</summary>
    private static int Distance(string a, string b)
    {
        var row = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            row[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            var previous = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var above = row[j];
                row[j] = Math.Min(Math.Min(above + 1, row[j - 1] + 1), previous + (a[i - 1] == b[j - 1] ? 0 : 1));
                previous = above;
            }
        }

        return row[b.Length];
    }
}
