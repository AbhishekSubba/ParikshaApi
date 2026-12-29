using System.Globalization;
using System.Text;

namespace Pariksha.Domain.Reports;

/// <summary>How money and file names are written on the documents the API makes.</summary>
public static class DocumentFormat
{
    /// <summary>
    /// Rupees with Indian digit grouping and two decimals: "INR 1,23,456.00". The letters INR are used and not the rupee sign, because the
    /// PDF's built-in font may have no glyph for it, and a box on a receipt is worse than three letters.
    /// </summary>
    public static string Inr(decimal amount)
    {
        var rounded = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        var text = Math.Abs(rounded).ToString("0.00", CultureInfo.InvariantCulture);
        var dot = text.IndexOf('.', StringComparison.Ordinal);
        var whole = text[..dot];
        var fraction = text[dot..];

        var grouped = whole.Length <= 3 ? whole : GroupByTwos(whole[..^3]) + "," + whole[^3..];
        return (rounded < 0 ? "-" : string.Empty) + "INR " + grouped + fraction;
    }

    private static string GroupByTwos(string digits)
    {
        var builder = new StringBuilder(digits.Length + digits.Length / 2);
        for (var i = 0; i < digits.Length; i++)
        {
            if (i > 0 && (digits.Length - i) % 2 == 0)
            {
                builder.Append(',');
            }

            builder.Append(digits[i]);
        }

        return builder.ToString();
    }

    /// <summary>A name that is safe to use as a file name: "RCT/2026-27/0001" becomes "RCT-2026-27-0001". Never empty.</summary>
    public static string FileName(string? name, string fallback = "document")
    {
        var builder = new StringBuilder();
        foreach (var c in name ?? string.Empty)
        {
            var keep = char.IsAsciiLetterOrDigit(c) || c is '-' or '_';
            if (keep)
            {
                builder.Append(c);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        var cleaned = builder.ToString().Trim('-');
        return cleaned.Length == 0 ? fallback : (cleaned.Length > 80 ? cleaned[..80].TrimEnd('-') : cleaned);
    }
}
