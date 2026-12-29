using System.Text.RegularExpressions;

namespace Pariksha.Domain.Messaging;

/// <summary>
/// What WhatsApp accepts as a template, and how the variables in it are found. A variable is a name in square brackets, "[Student name]".
/// The database reads the same pattern when it fills a template (fn_wa_fill), so the two always agree on what a variable is.
/// </summary>
public static partial class TemplateRules
{
    public const int NameMinLength = 3;
    public const int NameMaxLength = 60;
    public const int BodyMinLength = 20;
    public const int BodyMaxLength = 600;

    [GeneratedRegex(@"\[([^\[\]]+)\]")]
    private static partial Regex VariablePattern();

    /// <summary>The variables of a template, each once, in the order they first appear.</summary>
    public static IReadOnlyList<string> ExtractVariables(string? body)
    {
        if (string.IsNullOrEmpty(body))
        {
            return [];
        }

        var found = new List<string>();
        foreach (Match match in VariablePattern().Matches(body))
        {
            var name = match.Groups[1].Value;
            if (!found.Contains(name))
            {
                found.Add(name);
            }
        }

        return found;
    }

    /// <summary>The variables WhatsApp would not accept because we cannot fill them: any name that is not on our list.</summary>
    public static IReadOnlyList<string> FindUnknownVariables(string? body) =>
        ExtractVariables(body).Where(name => !TemplateVariables.IsKnown(name)).ToList();

    /// <summary>
    /// True when every opening bracket has its closing bracket, none is inside another, and none is left over. "Hello [Student name" and
    /// "Pay ]now[" are not templates WhatsApp can use.
    /// </summary>
    public static bool HasBalancedBrackets(string? body)
    {
        var open = false;
        foreach (var character in body ?? string.Empty)
        {
            switch (character)
            {
                case '[' when open:
                case ']' when !open:
                    return false;
                case '[':
                    open = true;
                    break;
                case ']':
                    open = false;
                    break;
            }
        }

        return !open;
    }
}
