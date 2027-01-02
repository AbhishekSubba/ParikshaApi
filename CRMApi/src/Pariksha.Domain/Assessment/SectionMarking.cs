using Pariksha.Domain.Content;

namespace Pariksha.Domain.Assessment;

/// <summary>How one type of question is marked in one section.</summary>
public sealed record SectionRule(string QuestionType, MarkingPattern Marking, decimal Unattempted = 0);

/// <summary>Works out the marking of a section and the marks it is worth.</summary>
public static class SectionMarking
{
    /// <summary>
    /// The rules of a section. They come from what the builder sent, else from what the section was saved with, else from the
    /// exam pattern. A type of question in the section that has no rule there is marked the way the exam pattern marks it, so
    /// every question has a marking.
    /// </summary>
    /// <param name="questionTypes">The types of the questions in the section.</param>
    public static IReadOnlyList<SectionRule> Rules(
        ExamPattern pattern,
        IReadOnlyList<SectionRule>? sent,
        IReadOnlyList<SectionRule> saved,
        IEnumerable<string> questionTypes)
    {
        var rules = new List<SectionRule>();
        if (sent is { Count: > 0 })
        {
            rules.AddRange(sent);

            // A passage question is marked like a single-answer one.
            if (rules.Find(rule => rule.QuestionType == QuestionTypes.Single) is { } single && rules.TrueForAll(rule => rule.QuestionType != QuestionTypes.Passage))
            {
                rules.Add(single with { QuestionType = QuestionTypes.Passage });
            }
        }
        else if (saved.Count > 0)
        {
            rules.AddRange(saved);
        }
        else
        {
            rules.AddRange(pattern.Marking.Select(pair => new SectionRule(pair.Key, pair.Value)));
        }

        foreach (var type in questionTypes.Distinct(StringComparer.Ordinal))
        {
            if (rules.TrueForAll(rule => rule.QuestionType != type))
            {
                rules.Add(new SectionRule(type, pattern.MarkingFor(type)));
            }
        }

        return rules;
    }

    /// <summary>
    /// Marks for a section: the questions in it at their own marks, and each place still open at the marks the section gives. When
    /// the section marks its types differently, an open place counts at the exam's own ratio of marks to questions. With "answer any N" (maxAttempt) it is the N largest marks, as the scorer counts them.
    /// </summary>
    public static decimal MarksFor(
        ExamPattern pattern, int questionCount, IReadOnlyCollection<string> questionTypes, IReadOnlyList<SectionRule> rules, int? maxAttempt = null)
    {
        var filled = questionTypes.Select(type => rules.First(rule => rule.QuestionType == type).Marking.Correct).ToList();

        var each = rules.Select(rule => rule.Marking.Correct).Distinct().ToList();
        var open = Math.Max(questionCount - questionTypes.Count, 0);
        var openMarks = each.Count == 1 ? each[0] : pattern.TotalMarks / pattern.TotalQuestions;
        return maxAttempt is { } limit && limit < questionCount
            ? filled.Concat(Enumerable.Repeat(openMarks, open)).OrderDescending().Take(limit).Sum()
            : filled.Sum() + (open * openMarks);
    }

    /// <summary>Whether these marks are the exam pattern's own, those of its second stage, or those of a paper of an earlier year.</summary>
    public static bool IsKnown(ExamPattern pattern, SectionRule rule)
    {
        var type = rule.QuestionType == QuestionTypes.Passage ? QuestionTypes.Single : rule.QuestionType;
        return pattern.MarkingFor(type) == rule.Marking
            || (type == QuestionTypes.Single && pattern.Tier2Marking == rule.Marking)
            || PaperTemplates.HasMarking(pattern.Code, type, rule.Marking);
    }
}
