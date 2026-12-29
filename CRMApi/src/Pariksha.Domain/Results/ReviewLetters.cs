using Pariksha.Domain.Attempts;

namespace Pariksha.Domain.Results;

/// <summary>
/// The review shows a paper exactly as the student saw it: the options in the order that student saw them, lettered A, B,
/// C from the top. The score is stored in each question's own letters, so the review turns them into the shown letters
/// with the same <see cref="PaperShuffle.OptionOrder"/> the paper used.
/// </summary>
public static class ReviewLetters
{
    /// <summary>The author's option index behind each shown position: element 0 is the option shown as A.</summary>
    public static int[] ShownOrder(long paperSeed, Guid questionId, int optionCount, bool shuffleOptions) =>
        PaperShuffle.OptionOrder(paperSeed, questionId, optionCount, shuffleOptions);

    /// <summary>
    /// The letters the student saw for some of the question's own letters, in alphabetical order. A letter that is not
    /// one of the question's options is left out.
    /// </summary>
    public static IReadOnlyList<string> ToShown(long paperSeed, Guid questionId, IReadOnlyList<string> ownKeys, bool shuffleOptions, IEnumerable<string> keys)
    {
        var order = ShownOrder(paperSeed, questionId, ownKeys.Count, shuffleOptions);

        var shown = new List<string>();
        foreach (var key in keys)
        {
            var index = IndexOf(ownKeys, key);
            if (index < 0)
            {
                continue;
            }

            var position = Array.IndexOf(order, index);
            if (position >= 0 && position < OptionKeys.MaxOptions)
            {
                shown.Add(OptionKeys.ForPosition(position));
            }
        }

        shown.Sort(StringComparer.Ordinal);
        return shown.Distinct(StringComparer.Ordinal).ToList();
    }

    private static int IndexOf(IReadOnlyList<string> keys, string key)
    {
        for (var i = 0; i < keys.Count; i++)
        {
            if (string.Equals(keys[i], key, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}
