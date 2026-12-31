using System.Text.RegularExpressions;

namespace Pariksha.Domain.Content;

/// <summary>
/// Where the picture of a question may come from: an https address, or a file the API serves itself from its folder of paper
/// pictures. The database has the same rule (ck_questions_figure).
/// </summary>
public static partial class PictureLinks
{
    /// <summary>The first part of the address of a picture the API serves. The React app puts the address of the API before it.</summary>
    public const string OwnPrefix = "/papers";

    [GeneratedRegex(@"\A/papers/[a-z0-9][a-z0-9-]{0,59}/[0-9a-f]{32}\.webp\z", RegexOptions.CultureInvariant)]
    private static partial Regex OwnPattern();

    public static bool IsOwn(string? value) => value is not null && OwnPattern().IsMatch(value);

    public static bool IsAllowed(string? value) =>
        IsOwn(value) || (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length > 0);
}
