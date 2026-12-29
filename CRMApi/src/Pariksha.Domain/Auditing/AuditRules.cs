using System.Text;
using System.Text.RegularExpressions;
using Pariksha.Domain.Identity;

namespace Pariksha.Domain.Auditing;

/// <summary>
/// What goes into the audit log and how an action is named. The API's filter asks these rules; they have no web types in them, so they are
/// tested on their own.
/// </summary>
public static class AuditRules
{
    /// <summary>
    /// A read that is written down anyway, because it hands out personal data or the books: an action whose name starts with one of these.
    /// (Export*, Reveal*, Download*).
    /// </summary>
    private static readonly string[] SensitiveReadPrefixes = ["export", "reveal", "download"];

    /// <summary>The controllers that are never written down. Signing in and out has its own record in the refresh tokens.</summary>
    private static readonly string[] SilentControllers = ["auth", "health"];

    private static readonly Regex RouteParameter = new(@"\{(\*{0,2}\w+)[^}]*\}", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>"AdminStaff" is "admin-staff", "ExportLedger" is "export-ledger", "CSVFile" is "csv-file".</summary>
    public static string Kebab(string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c))
            {
                var previous = i > 0 ? name[i - 1] : '\0';
                var next = i + 1 < name.Length ? name[i + 1] : '\0';
                var startsWord = i > 0
                    && (char.IsLower(previous) || char.IsDigit(previous) || (char.IsUpper(previous) && char.IsLower(next)));
                if (startsWord)
                {
                    builder.Append('-');
                }

                builder.Append(char.ToLowerInvariant(c));
            }
            else
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    /// <summary>"admin-staff.create", from the controller's and the action's names.</summary>
    public static string ActionName(string? controller, string? action) => $"{Kebab(controller)}.{Kebab(action)}";

    public static bool IsWrite(string? method) =>
        string.Equals(method, "POST", StringComparison.OrdinalIgnoreCase)
        || string.Equals(method, "PUT", StringComparison.OrdinalIgnoreCase)
        || string.Equals(method, "PATCH", StringComparison.OrdinalIgnoreCase)
        || string.Equals(method, "DELETE", StringComparison.OrdinalIgnoreCase);

    public static bool IsSensitiveRead(string? method, string? action) =>
        string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase)
        && !string.IsNullOrEmpty(action)
        && SensitiveReadPrefixes.Any(prefix => Kebab(action).StartsWith(prefix, StringComparison.Ordinal));

    /// <summary>
    /// Whether to write the request down. Only what STAFF did (and the platform owner), only what worked (a 2xx answer), and only what
    /// changed something or handed out personal data. A student's own actions are not audited: there are very many, and they change
    /// nothing of the institute's.
    /// </summary>
    public static bool ShouldRecord(string? method, int statusCode, string? role, string? controller, string? action)
    {
        if (string.IsNullOrEmpty(role) || string.Equals(role, Roles.Student, StringComparison.Ordinal))
        {
            return false;
        }

        if (statusCode is < 200 or > 299)
        {
            return false;
        }

        if (SilentControllers.Contains(Kebab(controller), StringComparer.Ordinal))
        {
            return false;
        }

        return IsWrite(method) || IsSensitiveRead(method, action);
    }

    /// <summary>The route as the code wrote it, without constraints: "api/v1/admin/staff/{id:guid}" becomes "api/v1/admin/staff/{id}".</summary>
    public static string CleanTemplate(string? template) =>
        string.IsNullOrWhiteSpace(template) ? string.Empty : RouteParameter.Replace(template.Trim().Trim('/'), "{$1}");

    /// <summary>
    /// The record an action worked on: the route value called "id", or else the first value whose name ends in "Id" and holds a GUID
    /// ("studentId", "campaignId"). Null when the address names no record.
    /// </summary>
    public static Guid? PickEntityId(IEnumerable<KeyValuePair<string, string?>> routeValues)
    {
        Guid? first = null;
        foreach (var (key, value) in routeValues)
        {
            if (!Guid.TryParse(value, out var id))
            {
                continue;
            }

            if (string.Equals(key, "id", StringComparison.OrdinalIgnoreCase))
            {
                return id;
            }

            if (first is null && key.EndsWith("Id", StringComparison.OrdinalIgnoreCase))
            {
                first = id;
            }
        }

        return first;
    }
}
