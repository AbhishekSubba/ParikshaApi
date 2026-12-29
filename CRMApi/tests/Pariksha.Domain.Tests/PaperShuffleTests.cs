using Pariksha.Domain.Attempts;

namespace Pariksha.Domain.Tests;

public class PaperShuffleTests
{
    private static readonly Guid SectionA = Guid.Parse("00000000-0000-7000-8000-000000000a01");
    private static readonly Guid SectionB = Guid.Parse("00000000-0000-7000-8000-000000000a02");
    private static readonly Guid Passage = Guid.Parse("00000000-0000-7000-8000-000000000b01");
    private static readonly Guid OtherPassage = Guid.Parse("00000000-0000-7000-8000-000000000b02");

    private static Guid Question(int number) => Guid.Parse($"00000000-0000-7000-8000-0000000001{number:00}");

    private static List<PaperSlot> TwoSections()
    {
        // Section A: 12 questions, 5 and 6 and 7 share a passage. Section B: 8 questions, 14 and 15 share another.
        var slots = new List<PaperSlot>();
        for (var number = 1; number <= 12; number++)
        {
            Guid? passage = number is 5 or 6 or 7 ? Passage : null;
            slots.Add(new PaperSlot(Question(number), SectionA, passage));
        }

        for (var number = 13; number <= 20; number++)
        {
            Guid? passage = number is 14 or 15 ? OtherPassage : null;
            slots.Add(new PaperSlot(Question(number), SectionB, passage));
        }

        return slots;
    }

    [Fact]
    public void Without_shuffling_the_authors_order_is_kept()
    {
        var authored = TwoSections();

        var order = PaperShuffle.QuestionOrder(123, authored, shuffle: false);

        Assert.Equal(authored.Select(slot => slot.QuestionId).ToArray(), order.Select(slot => slot.QuestionId).ToArray());
    }

    [Fact]
    public void Shuffling_keeps_every_question_once()
    {
        var authored = TwoSections();

        var order = PaperShuffle.QuestionOrder(98765, authored, shuffle: true);

        Assert.Equal(authored.Count, order.Count);
        Assert.Equal(
            authored.Select(slot => slot.QuestionId).OrderBy(id => id).ToArray(),
            order.Select(slot => slot.QuestionId).OrderBy(id => id).ToArray());
    }

    [Fact]
    public void Questions_never_leave_their_section()
    {
        for (var seed = 1; seed <= 25; seed++)
        {
            var order = PaperShuffle.QuestionOrder(seed, TwoSections(), shuffle: true);

            Assert.All(order.Take(12), slot => Assert.Equal(SectionA, slot.SectionId));
            Assert.All(order.Skip(12), slot => Assert.Equal(SectionB, slot.SectionId));
        }
    }

    [Fact]
    public void Questions_of_one_passage_stay_together_in_the_authors_order()
    {
        for (var seed = -10; seed <= 30; seed++)
        {
            var ids = PaperShuffle.QuestionOrder(seed, TwoSections(), shuffle: true).Select(slot => slot.QuestionId).ToList();

            var first = ids.IndexOf(Question(5));
            Assert.Equal(new[] { Question(5), Question(6), Question(7) }, ids.Skip(first).Take(3).ToArray());

            var other = ids.IndexOf(Question(14));
            Assert.Equal(new[] { Question(14), Question(15) }, ids.Skip(other).Take(2).ToArray());
        }
    }

    [Fact]
    public void A_passage_that_the_author_split_up_is_still_brought_together()
    {
        var authored = new List<PaperSlot>
        {
            new(Question(1), SectionA, Passage),
            new(Question(2), SectionA, null),
            new(Question(3), SectionA, Passage),
            new(Question(4), SectionA, null),
        };

        for (var seed = 1; seed <= 20; seed++)
        {
            var ids = PaperShuffle.QuestionOrder(seed, authored, shuffle: true).Select(slot => slot.QuestionId).ToList();

            Assert.Equal(1, ids.IndexOf(Question(3)) - ids.IndexOf(Question(1)));
        }
    }

    [Fact]
    public void The_same_seed_gives_the_same_paper_and_other_seeds_give_other_papers()
    {
        var first = PaperShuffle.QuestionOrder(555, TwoSections(), shuffle: true).Select(slot => slot.QuestionId).ToArray();
        var again = PaperShuffle.QuestionOrder(555, TwoSections(), shuffle: true).Select(slot => slot.QuestionId).ToArray();

        Assert.Equal(first, again);

        var different = Enumerable.Range(1, 20)
            .Select(seed => PaperShuffle.QuestionOrder(seed, TwoSections(), shuffle: true).Select(slot => slot.QuestionId).ToArray())
            .Count(order => !order.SequenceEqual(first));
        Assert.True(different >= 19, "Papers for different seeds should differ.");
    }

    [Fact]
    public void A_shuffled_paper_is_not_just_the_authors_order()
    {
        var authored = TwoSections().Select(slot => slot.QuestionId).ToArray();

        var moved = Enumerable.Range(1, 20)
            .Count(seed => !PaperShuffle.QuestionOrder(seed, TwoSections(), shuffle: true).Select(slot => slot.QuestionId).SequenceEqual(authored));

        Assert.True(moved >= 19);
    }

    [Fact]
    public void A_single_question_and_an_empty_paper_are_returned_as_they_are()
    {
        Assert.Empty(PaperShuffle.QuestionOrder(1, [], shuffle: true));

        var one = new List<PaperSlot> { new(Question(1), SectionA, null) };
        Assert.Equal(Question(1), Assert.Single(PaperShuffle.QuestionOrder(1, one, shuffle: true)).QuestionId);
    }

    // The order of a paper decides how stored answers are read back, so it must never change between releases.
    // These values were worked out with an independent implementation (a Python port of the same steps).
    [Theory]
    [InlineData(123456789L, 4, new[] { 2, 3, 1, 0 })]
    [InlineData(123456789L, 6, new[] { 3, 0, 1, 2, 5, 4 })]
    [InlineData(-987654321L, 4, new[] { 3, 1, 2, 0 })]
    [InlineData(-987654321L, 6, new[] { 0, 2, 1, 5, 3, 4 })]
    public void The_option_order_for_a_known_seed_never_changes(long seed, int count, int[] expected)
    {
        var question = Guid.Parse("00000000-0000-7000-8000-000000000f31");

        Assert.Equal(expected, PaperShuffle.OptionOrder(seed, question, count, shuffle: true));
    }

    [Theory]
    [InlineData(123456789L, new[] { 6, 2, 1, 3, 4, 5 })]
    [InlineData(-987654321L, new[] { 1, 6, 3, 4, 5, 2 })]
    public void The_question_order_for_a_known_seed_never_changes(long seed, int[] expected)
    {
        var section = Guid.Parse("00000000-0000-7000-8000-000000000a01");
        var passage = Guid.Parse("00000000-0000-7000-8000-000000000b01");
        Guid Id(int number) => Guid.Parse($"00000000-0000-7000-8000-000000000{100 + number}");
        var authored = new List<PaperSlot>
        {
            new(Id(1), section, null),
            new(Id(2), section, null),
            new(Id(3), section, passage),
            new(Id(4), section, passage),
            new(Id(5), section, null),
            new(Id(6), section, null),
        };

        var order = PaperShuffle.QuestionOrder(seed, authored, shuffle: true).Select(slot => slot.QuestionId).ToArray();

        Assert.Equal(expected.Select(Id).ToArray(), order);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(6)]
    public void The_option_order_is_a_permutation(int count)
    {
        for (var seed = 1; seed <= 30; seed++)
        {
            var order = PaperShuffle.OptionOrder(seed, Guid.NewGuid(), count, shuffle: true);

            Assert.Equal(Enumerable.Range(0, count).ToArray(), order.OrderBy(position => position).ToArray());
        }
    }

    [Fact]
    public void Without_shuffling_the_options_keep_their_places()
    {
        Assert.Equal(new[] { 0, 1, 2, 3 }, PaperShuffle.OptionOrder(99, Guid.NewGuid(), 4, shuffle: false));
        Assert.Empty(PaperShuffle.OptionOrder(99, Guid.NewGuid(), 0, shuffle: true));
        Assert.Equal(new[] { 0 }, PaperShuffle.OptionOrder(99, Guid.NewGuid(), 1, shuffle: true));
    }

    [Fact]
    public void Each_question_gets_its_own_option_order()
    {
        var orders = Enumerable.Range(1, 12)
            .Select(number => string.Join(',', PaperShuffle.OptionOrder(4242, Question(number), 6, shuffle: true)))
            .Distinct()
            .Count();

        Assert.True(orders > 6, "Questions in one attempt should not all share one option order.");
    }

    [Fact]
    public void A_letter_the_student_saw_maps_back_to_the_questions_own_letter()
    {
        var question = Guid.Parse("00000000-0000-7000-8000-000000000f31");
        string[] ownKeys = ["A", "B", "C", "D"];

        // With seed 123456789 the student sees the options in the author's order 2, 3, 1, 0 (see the test above).
        Assert.Equal("C", PaperShuffle.RealKey(123456789, question, ownKeys, true, "A"));
        Assert.Equal("D", PaperShuffle.RealKey(123456789, question, ownKeys, true, "B"));
        Assert.Equal("B", PaperShuffle.RealKey(123456789, question, ownKeys, true, "C"));
        Assert.Equal("A", PaperShuffle.RealKey(123456789, question, ownKeys, true, "D"));
    }

    [Fact]
    public void Real_keys_cover_every_option_exactly_once()
    {
        string[] ownKeys = ["A", "B", "C", "D", "E"];

        for (var seed = 1; seed <= 20; seed++)
        {
            var question = Guid.NewGuid();
            var real = Enumerable.Range(0, ownKeys.Length)
                .Select(position => PaperShuffle.RealKey(seed, question, ownKeys, true, OptionKeys.ForPosition(position)))
                .ToArray();

            Assert.Equal(ownKeys, real.OrderBy(key => key, StringComparer.Ordinal).ToArray());
        }
    }

    [Fact]
    public void Without_shuffling_the_letters_are_the_same()
    {
        string[] ownKeys = ["A", "B", "C", "D"];

        Assert.Equal("C", PaperShuffle.RealKey(7, Guid.NewGuid(), ownKeys, false, "C"));
    }

    [Fact]
    public void A_letter_the_question_does_not_have_gives_nothing()
    {
        string[] ownKeys = ["A", "B", "C", "D"];
        var question = Guid.NewGuid();

        Assert.Null(PaperShuffle.RealKey(7, question, ownKeys, true, "E"));
        Assert.Null(PaperShuffle.RealKey(7, question, ownKeys, true, "Z"));
        Assert.Null(PaperShuffle.RealKey(7, question, ownKeys, true, "a"));
        Assert.Null(PaperShuffle.RealKey(7, question, ownKeys, true, ""));
        Assert.Null(PaperShuffle.RealKey(7, question, ownKeys, true, "AB"));
    }
}
