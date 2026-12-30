using System.Globalization;
using Pariksha.Domain.Attempts;
using Pariksha.Domain.Content;

namespace Pariksha.Domain.Results;

/// <summary>
/// Marks one attempt against the answer key. It is a pure function of the key, the saved answers and the attempt's
/// paper seed, so scoring the same attempt twice gives the same marks, and a corrected key can be applied by scoring
/// again.
///
/// The rules:
/// <list type="bullet">
/// <item>A single-answer or passage question is right only when exactly the right option is chosen. Two options is wrong.</item>
/// <item>A multiple-answer question is right when exactly the right options are chosen, wrong when any chosen option is
/// not right, and, when only some of the right ones are chosen, partly right if the section gives partial marks (marks for
/// each chosen option, never above the full marks) and wrong if it does not.</item>
/// <item>A numerical answer is right when it is within the tolerance of the answer (exactly, when the tolerance is 0).
/// Text that is not a number is wrong. An empty answer is a skip.</item>
/// <item>When the key accepts other answers too, the student gets the best of what each accepted answer would give.</item>
/// <item>A question that was dropped gives everyone its full marks, answered or not. In a section with "answer any N" it
/// gives them only to a student who answered it, because nobody has to answer every question there.</item>
/// <item>A skipped question gets the section's marks for no answer, which is zero unless the test says otherwise.</item>
/// <item>"Answer any N": in a section with a limit, the first N questions the student answered, in the order the student
/// SAW them, count. Any further answer counts for nothing, and the maximum score of the section is the N largest marks.</item>
/// </list>
/// The letters a student saved are the letters shown on screen. They are turned back into the question's own letters
/// with <see cref="PaperShuffle.RealKey"/> before anything is compared.
/// </summary>
public static class Scorer
{
    /// <summary>Gives up on a number this far from the answer. Floating point cannot hold 0.1 exactly, so equal numbers need a little room.</summary>
    private const double NumericEpsilon = 1e-9;

    public static ScoreCard Score(
        IReadOnlyList<ScoringQuestion> questions,
        IReadOnlyList<SavedAnswerRecord> answers,
        long paperSeed,
        bool shuffleQuestions,
        bool shuffleOptions)
    {
        var authored = AuthoredOrder(questions);
        var shown = ShownOrder(authored, paperSeed, shuffleQuestions);
        var position = new Dictionary<Guid, int>(shown.Count);
        for (var i = 0; i < shown.Count; i++)
        {
            position[shown[i].QuestionId] = i;
        }

        var saved = new Dictionary<Guid, SavedAnswerRecord>();
        foreach (var answer in answers)
        {
            saved[answer.QuestionId] = answer;
        }

        var graded = new Dictionary<Guid, Graded>(authored.Count);
        foreach (var question in authored)
        {
            saved.TryGetValue(question.QuestionId, out var answer);
            graded[question.QuestionId] = Grade(question, answer, paperSeed, shuffleOptions);
        }

        var scores = new List<QuestionScore>(authored.Count);
        var sections = new List<SectionScore>();

        foreach (var group in authored.GroupBy(question => question.SectionId))
        {
            var inSection = group.ToList();
            var counted = ChooseCounted(inSection, graded, position);

            var sectionScores = inSection
                .Select(question => Finish(question, graded[question.QuestionId], counted.Contains(question.QuestionId), IsLimited(inSection)))
                .ToList();
            scores.AddRange(sectionScores);
            sections.Add(Summarise(inSection, sectionScores));
        }

        return Total(sections, scores);
    }

    /// <summary>The questions in the order the author set: sections first, then the order inside a section.</summary>
    public static IReadOnlyList<ScoringQuestion> AuthoredOrder(IEnumerable<ScoringQuestion> questions) =>
        questions
            .OrderBy(question => question.SectionOrder)
            .ThenBy(question => question.DisplayOrder)
            .ThenBy(question => question.QuestionId)
            .ToList();

    /// <summary>The questions in the order one student met them. Must use the same calls as the paper the student was given.</summary>
    public static IReadOnlyList<ScoringQuestion> ShownOrder(IReadOnlyList<ScoringQuestion> authored, long paperSeed, bool shuffleQuestions)
    {
        var byId = authored.ToDictionary(question => question.QuestionId);
        var slots = authored.Select(question => new PaperSlot(question.QuestionId, question.SectionId, question.PassageId)).ToList();

        return PaperShuffle.QuestionOrder(paperSeed, slots, shuffleQuestions).Select(slot => byId[slot.QuestionId]).ToList();
    }

    // ------------------------------------------------------------------ One answer

    private sealed record Graded(string Outcome, IReadOnlyList<string> OwnKeys, string NumericText, int TimeSeconds, int ChosenCount);

    private static Graded Grade(ScoringQuestion question, SavedAnswerRecord? answer, long paperSeed, bool shuffleOptions)
    {
        if (answer is null)
        {
            return new Graded(QuestionOutcomes.Skipped, [], string.Empty, 0, 0);
        }

        var time = Math.Max(answer.TimeSpentSeconds, 0);

        if (question.Type == ScoredQuestionTypes.Numerical)
        {
            var text = (answer.NumericText ?? string.Empty).Trim();
            var outcome = text.Length == 0
                ? QuestionOutcomes.Skipped
                : question.MarksToAll || IsNumericRight(question, text) ? QuestionOutcomes.Correct : QuestionOutcomes.Wrong;

            return new Graded(outcome, [], text, time, text.Length == 0 ? 0 : 1);
        }

        var own = ToOwnKeys(question, answer.SelectedKeys ?? [], paperSeed, shuffleOptions);
        return new Graded(GradeChoice(question, own), own, string.Empty, time, own.Count);
    }

    /// <summary>The question's own letters behind the letters the student saw. A letter the question does not have is ignored.</summary>
    private static List<string> ToOwnKeys(ScoringQuestion question, IReadOnlyList<string> shownKeys, long paperSeed, bool shuffleOptions)
    {
        var own = new List<string>();
        foreach (var shown in shownKeys.Distinct(StringComparer.Ordinal))
        {
            var real = PaperShuffle.RealKey(paperSeed, question.QuestionId, question.OptionKeys, shuffleOptions, shown);
            if (real is not null && !own.Contains(real))
            {
                own.Add(real);
            }
        }

        own.Sort(StringComparer.Ordinal);
        return own;
    }

    private static string GradeChoice(ScoringQuestion question, IReadOnlyList<string> chosen)
    {
        if (chosen.Count == 0)
        {
            return QuestionOutcomes.Skipped;
        }

        if (question.MarksToAll)
        {
            return QuestionOutcomes.Correct;
        }

        var chosenSet = chosen.ToHashSet(StringComparer.Ordinal);
        var best = GradeAgainst(question, chosenSet, question.CorrectKeys);
        foreach (var alternate in question.Alternates ?? [])
        {
            if (best == QuestionOutcomes.Correct)
            {
                break;
            }

            var outcome = GradeAgainst(question, chosenSet, alternate.Keys.ToHashSet(StringComparer.Ordinal));
            best = outcome == QuestionOutcomes.Wrong ? best : outcome;
        }

        return best;
    }

    /// <summary>What a choice gives when these are the right options.</summary>
    private static string GradeAgainst(ScoringQuestion question, HashSet<string> chosenSet, IReadOnlySet<string> correct)
    {
        if (question.Type == ScoredQuestionTypes.Multiple)
        {
            if (!chosenSet.IsSubsetOf(correct))
            {
                return QuestionOutcomes.Wrong;
            }

            if (chosenSet.Count == correct.Count)
            {
                return QuestionOutcomes.Correct;
            }

            return question.PartialPerOption is > 0 ? QuestionOutcomes.Partial : QuestionOutcomes.Wrong;
        }

        // Single and passage: exactly the right option. Two chosen can never be right.
        return chosenSet.Count == 1 && chosenSet.SetEquals(correct) ? QuestionOutcomes.Correct : QuestionOutcomes.Wrong;
    }

    private static bool IsNumericRight(ScoringQuestion question, string text)
    {
        if (!TryParseNumber(text, out var given))
        {
            return false;
        }

        return (question.NumericAnswer is { } expected && IsNear(given, expected, question.NumericTolerance ?? 0))
            || (question.Alternates ?? []).Any(alternate => alternate.Value is { } other && IsNear(given, other, alternate.Tolerance));
    }

    private static bool IsNear(double given, double expected, double wanted)
    {
        var tolerance = Math.Max(wanted, 0);
        var allowed = tolerance > 0
            ? tolerance + NumericEpsilon
            : NumericEpsilon * Math.Max(1, Math.Abs(expected));

        return Math.Abs(given - expected) <= allowed;
    }

    /// <summary>Reads a typed number the way a student writes it: a dot for the decimal point, a minus sign that may be the typographic one.</summary>
    public static bool TryParseNumber(string text, out double value)
    {
        var cleaned = text.Trim().Replace('−', '-').Replace(" ", string.Empty, StringComparison.Ordinal);
        return double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
    }

    // ------------------------------------------------------------------ One section

    /// <summary>
    /// The questions of a section that take part in the marks. Every question, unless the section says "answer any N":
    /// then the first N answered ones in the order the student saw them, and, if fewer than N were answered, the first
    /// unanswered ones to make up N (they carry the marks for no answer).
    /// </summary>
    private static HashSet<Guid> ChooseCounted(
        IReadOnlyList<ScoringQuestion> inSection,
        IReadOnlyDictionary<Guid, Graded> graded,
        IReadOnlyDictionary<Guid, int> position)
    {
        if (!IsLimited(inSection))
        {
            return inSection.Select(question => question.QuestionId).ToHashSet();
        }

        var cap = inSection[0].MaxAttemptQuestions!.Value;
        var seen = inSection.OrderBy(question => position[question.QuestionId]).ToList();
        var answered = seen.Where(question => graded[question.QuestionId].Outcome != QuestionOutcomes.Skipped).Take(cap).ToList();
        var counted = answered.Select(question => question.QuestionId).ToHashSet();

        foreach (var question in seen.Where(question => !counted.Contains(question.QuestionId)))
        {
            if (counted.Count >= cap)
            {
                break;
            }

            // A skipped question, or one that was answered but over the limit, cannot be reached here: the answered ones are taken first.
            counted.Add(question.QuestionId);
        }

        return counted;
    }

    /// <summary>Whether the section says "answer any N" and has more than N questions.</summary>
    private static bool IsLimited(IReadOnlyList<ScoringQuestion> inSection) =>
        inSection[0].MaxAttemptQuestions is { } cap && cap > 0 && cap < inSection.Count;

    private static QuestionScore Finish(ScoringQuestion question, Graded graded, bool counted, bool limited)
    {
        if (!counted)
        {
            // Past the limit of the section: nothing to the score, and it reads as left out.
            return new QuestionScore(question.QuestionId, question.SectionId, QuestionOutcomes.Skipped, 0, false, graded.TimeSeconds, graded.OwnKeys, graded.NumericText);
        }

        var marks = graded.Outcome switch
        {
            QuestionOutcomes.Correct => question.MarksCorrect,
            QuestionOutcomes.Partial => Math.Min(question.MarksCorrect, graded.ChosenCount * (question.PartialPerOption ?? 0)),
            QuestionOutcomes.Wrong => -question.MarksNegative,
            _ => question.MarksToAll && !limited ? question.MarksCorrect : question.MarksUnattempted,
        };

        return new QuestionScore(
            question.QuestionId,
            question.SectionId,
            graded.Outcome,
            Round(marks),
            true,
            graded.TimeSeconds,
            graded.OwnKeys,
            graded.NumericText);
    }

    private static SectionScore Summarise(IReadOnlyList<ScoringQuestion> inSection, IReadOnlyList<QuestionScore> scores)
    {
        var counted = scores.Where(score => score.Counted).ToList();
        var limit = inSection[0].MaxAttemptQuestions;

        // The most the section can give: every question, or the N that carry the most marks.
        var marks = inSection.Select(question => question.MarksCorrect).OrderByDescending(value => value).ToList();
        var take = limit is { } cap && cap > 0 && cap < marks.Count ? cap : marks.Count;

        return new SectionScore(
            inSection[0].SectionId,
            Round(counted.Sum(score => score.Marks)),
            Round(marks.Take(take).Sum()),
            counted.Count(score => score.Outcome == QuestionOutcomes.Correct),
            counted.Count(score => score.Outcome == QuestionOutcomes.Partial),
            counted.Count(score => score.Outcome == QuestionOutcomes.Wrong),
            counted.Count(score => score.Outcome == QuestionOutcomes.Skipped),
            scores.Sum(score => score.TimeSeconds));
    }

    private static ScoreCard Total(IReadOnlyList<SectionScore> sections, IReadOnlyList<QuestionScore> scores)
    {
        var counted = scores.Where(score => score.Counted).ToList();
        var gained = counted.Where(score => score.Marks > 0).Sum(score => score.Marks);
        var lost = -counted.Where(score => score.Marks < 0).Sum(score => score.Marks);

        var correct = counted.Count(score => score.Outcome == QuestionOutcomes.Correct);
        var partial = counted.Count(score => score.Outcome == QuestionOutcomes.Partial);
        var wrong = counted.Count(score => score.Outcome == QuestionOutcomes.Wrong);
        var skipped = counted.Count(score => score.Outcome == QuestionOutcomes.Skipped);
        var attempted = correct + partial + wrong;

        return new ScoreCard(
            Round(gained - lost),
            Round(sections.Sum(section => section.MaxScore)),
            Round(gained),
            Round(lost),
            counted.Count,
            attempted,
            correct,
            partial,
            wrong,
            skipped,
            attempted == 0 ? 0 : Math.Round(100m * correct / attempted, 2, MidpointRounding.AwayFromZero),
            sections,
            scores);
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
