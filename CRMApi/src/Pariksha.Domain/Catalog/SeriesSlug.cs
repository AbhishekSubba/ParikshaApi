using System.Text;

namespace Pariksha.Domain.Catalog;

/// <summary>Makes the public address of a series from its name: "JEE Main 2027" becomes "jee-main-2027".</summary>
public static class SeriesSlug
{
    public const int MaxLength = 70;

    public static string From(string? name)
    {
        var builder = new StringBuilder();
        var pendingDash = false;

        foreach (var character in (name ?? string.Empty).Trim().ToLowerInvariant())
        {
            // Only plain letters and numbers. Accents, symbols and other scripts count as a separator.
            if (character is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                if (pendingDash && builder.Length > 0)
                {
                    builder.Append('-');
                }

                pendingDash = false;
                builder.Append(character);
            }
            else
            {
                pendingDash = true;
            }

            if (builder.Length >= MaxLength)
            {
                break;
            }
        }

        var slug = builder.ToString().TrimEnd('-');
        return slug.Length == 0 ? "series" : slug;
    }
}
