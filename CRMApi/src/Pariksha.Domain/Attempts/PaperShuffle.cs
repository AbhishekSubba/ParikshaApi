namespace Pariksha.Domain.Attempts;

/// <summary>A question's place in the paper as the author arranged it. Passage is the passage it belongs to, if any.</summary>
public readonly record struct PaperSlot(Guid QuestionId, Guid SectionId, Guid? PassageId);

/// <summary>
/// How a test shuffles itself for one attempt. The order is a function of the attempt's seed and the ids, nothing
/// else, so a page reload, a second device and the result review all see the same paper, and nothing about the order
/// has to be stored.
///
/// Questions are shuffled inside their own section (a section never mixes with the next). Questions that share a
/// passage stay together, in the author's order, and move as one block. Options are shuffled per question and the
/// student sees them lettered A, B, C... from the top. The seed picks the order; the answers a student saves use
/// the letters they saw. Module 5 turns those letters back into the question's own letters with RealKey, before it
/// marks anything.
/// </summary>
public static class PaperShuffle
{
    /// <summary>
    /// The questions in the order the student meets them. <paramref name="authored"/> must already be in section
    /// order and, inside a section, in the author's order.
    /// </summary>
    public static IReadOnlyList<PaperSlot> QuestionOrder(long seed, IReadOnlyList<PaperSlot> authored, bool shuffle)
    {
        if (!shuffle || authored.Count < 2)
        {
            return authored;
        }

        var ordered = new List<PaperSlot>(authored.Count);
        var start = 0;
        while (start < authored.Count)
        {
            var end = start + 1;
            while (end < authored.Count && authored[end].SectionId == authored[start].SectionId)
            {
                end++;
            }

            ordered.AddRange(ShuffleSection(seed, authored, start, end));
            start = end;
        }

        return ordered;
    }

    /// <summary>
    /// The author's option positions in the order the student sees them: element 0 is the option shown as A.
    /// Without shuffling it is 0, 1, 2... .
    /// </summary>
    public static int[] OptionOrder(long seed, Guid questionId, int optionCount, bool shuffle)
    {
        var order = new int[Math.Max(optionCount, 0)];
        for (var i = 0; i < order.Length; i++)
        {
            order[i] = i;
        }

        if (shuffle && order.Length > 1)
        {
            Shuffle(order, new SplitMix64(Combine(seed, questionId)));
        }

        return order;
    }

    /// <summary>
    /// The question's own letter behind the letter the student saw. <paramref name="ownKeys"/> are the question's
    /// letters in the author's order. Null when the letter the student saw does not exist on this question.
    /// </summary>
    public static string? RealKey(long seed, Guid questionId, IReadOnlyList<string> ownKeys, bool shuffle, string shownKey)
    {
        var shownPosition = OptionKeys.PositionOf(shownKey);
        if (shownPosition < 0 || shownPosition >= ownKeys.Count)
        {
            return null;
        }

        var order = OptionOrder(seed, questionId, ownKeys.Count, shuffle);
        return ownKeys[order[shownPosition]];
    }

    private static IEnumerable<PaperSlot> ShuffleSection(long seed, IReadOnlyList<PaperSlot> authored, int start, int end)
    {
        // A block is one question, or all the questions of one passage in this section.
        var blocks = new List<List<PaperSlot>>();
        var blockOfPassage = new Dictionary<Guid, List<PaperSlot>>();
        for (var i = start; i < end; i++)
        {
            var slot = authored[i];
            if (slot.PassageId is { } passage)
            {
                if (!blockOfPassage.TryGetValue(passage, out var block))
                {
                    block = [];
                    blockOfPassage[passage] = block;
                    blocks.Add(block);
                }

                block.Add(slot);
            }
            else
            {
                blocks.Add([slot]);
            }
        }

        Shuffle(blocks, new SplitMix64(Combine(seed, authored[start].SectionId)));
        return blocks.SelectMany(block => block);
    }

    /// <summary>Fisher-Yates, front to back, with a generator that gives the same numbers for the same seed on every machine.</summary>
    private static void Shuffle<T>(IList<T> items, SplitMix64 random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = (int)(random.Next() % (ulong)(i + 1));
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    private static ulong Combine(long seed, Guid id) => unchecked((ulong)seed ^ StableHash(id));

    /// <summary>FNV-1a over the id's bytes. Guid.GetHashCode changes from one run to the next, so it cannot seed anything.</summary>
    private static ulong StableHash(Guid id)
    {
        Span<byte> bytes = stackalloc byte[16];
        id.TryWriteBytes(bytes);

        var hash = 14695981039346656037UL;
        foreach (var value in bytes)
        {
            hash ^= value;
            hash *= 1099511628211UL;
        }

        return hash;
    }

    /// <summary>A small, fixed generator (SplitMix64). System.Random may change its numbers between .NET versions.</summary>
    private struct SplitMix64
    {
        private ulong _state;

        public SplitMix64(ulong seed)
        {
            _state = seed;
        }

        public ulong Next()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                var z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }
    }
}
