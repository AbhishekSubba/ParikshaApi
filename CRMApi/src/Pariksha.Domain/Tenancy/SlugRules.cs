using System.Text.RegularExpressions;

namespace Pariksha.Domain.Tenancy;

/// <summary>
/// The slug names an institute in the X-Tenant header and in the Razorpay webhook URL, so it is
/// lower case letters, digits and hyphens, 3 to 40 characters, and cannot be changed later.
/// </summary>
public static partial class SlugRules
{
    private static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
    {
        "www", "api", "app", "admin", "platform", "root", "superadmin", "login", "static", "assets", "webhooks", "hangfire", "swagger", "health",
    };

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{1,38}[a-z0-9]$")]
    private static partial Regex SlugPattern();

    public static bool IsValid(string? slug) => slug is not null && SlugPattern().IsMatch(slug) && !slug.Contains("--", StringComparison.Ordinal);

    public static bool IsReserved(string? slug) => slug is not null && Reserved.Contains(slug);
}
