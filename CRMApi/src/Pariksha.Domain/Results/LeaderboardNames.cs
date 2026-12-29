using System.Globalization;

namespace Pariksha.Domain.Results;

/// <summary>What a leaderboard prints for a student. A student who has not agreed to show their name appears as initials.</summary>
public static class LeaderboardNames
{
    public static string Display(string fullName, bool showName, bool isYou)
    {
        var name = Collapse(fullName);
        return isYou || showName ? (name.Length == 0 ? "Student" : name) : Initials(name);
    }

    /// <summary>"Rahul Deshmukh" is "R. D.", and "Rahul" is "R.". At most three letters, so a long name stays short.</summary>
    public static string Initials(string fullName)
    {
        var letters = Collapse(fullName)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(FirstLetter)
            .Where(letter => letter.Length > 0)
            .Take(3)
            .Select(letter => letter + ".")
            .ToList();

        return letters.Count == 0 ? "Student" : string.Join(' ', letters);
    }

    private static string FirstLetter(string word)
    {
        foreach (var rune in word.EnumerateRunes())
        {
            if (System.Text.Rune.IsLetter(rune))
            {
                return rune.ToString().ToUpperInvariant();
            }
        }

        return string.Empty;
    }

    private static string Collapse(string? value) =>
        string.Join(' ', (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
