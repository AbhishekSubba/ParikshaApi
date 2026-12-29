namespace Pariksha.Domain.Messaging;

/// <summary>
/// The messages with which a family asks us to stop. Only a message that is nothing but one of these counts, so "please do not stop the
/// classes" does not switch anyone off. Punctuation, capitals and spaces do not matter: "Stop.", "STOP!" and " stop " are the same.
/// </summary>
public static class StopWords
{
    private static readonly HashSet<string> Words = new(StringComparer.Ordinal)
    {
        "stop",
        "stop all",
        "stopall",
        "unsubscribe",
        "cancel",
        "end",
        "quit",
        "opt out",
        "optout",
    };

    public static bool IsStop(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return false;
        }

        // Keep letters and single spaces only.
        var cleaned = new List<char>(message.Length);
        foreach (var character in message)
        {
            if (char.IsLetter(character))
            {
                cleaned.Add(char.ToLowerInvariant(character));
            }
            else if (char.IsWhiteSpace(character) && cleaned.Count > 0 && cleaned[^1] != ' ')
            {
                cleaned.Add(' ');
            }
        }

        return Words.Contains(new string(cleaned.ToArray()).Trim());
    }
}
