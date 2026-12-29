namespace Pariksha.Domain.Content;

/// <summary>One thing a question still needs before it can be published. The ids are the React app's ChecklistId.</summary>
public sealed record ChecklistItem(string Id, bool Done);

/// <summary>What the checklist reads from a question. Rich text is already cleaned.</summary>
public sealed record ChecklistInput(
    string Type,
    string StemHtml,
    string SolutionHtml,
    IReadOnlyList<ChecklistOption> Options,
    bool HasNumericAnswer,
    bool HasPassage,
    string PassageBodyHtml);

public sealed record ChecklistOption(string Key, string Html, bool Correct);

/// <summary>
/// The rules a question must pass to be published. This is the same list as the React app's
/// checklistFor in src/lib/questionRules.ts, so a question that passes in the editor is accepted here.
/// </summary>
public static class QuestionChecklist
{
    public const string Stem = "stem";
    public const string Passage = "passage";
    public const string Options = "options";
    public const string Answer = "answer";
    public const string Numeric = "numeric";
    public const string Solution = "solution";

    public static IReadOnlyList<ChecklistItem> For(ChecklistInput question)
    {
        var items = new List<ChecklistItem> { new(Stem, !RichTextRules.IsBlank(question.StemHtml)) };

        if (question.Type == QuestionTypes.Passage)
        {
            items.Add(new ChecklistItem(Passage, question.HasPassage && !RichTextRules.IsBlank(question.PassageBodyHtml)));
        }

        if (QuestionTypes.UsesOptions(question.Type))
        {
            var allFilled = question.Options.Count == OptionKeys.Standard.Count
                && question.Options.All(option => !RichTextRules.IsBlank(option.Html));
            items.Add(new ChecklistItem(Options, allFilled));

            var correct = question.Options.Count(option => option.Correct);
            var exactlyOne = question.Type != QuestionTypes.Multiple;
            items.Add(new ChecklistItem(Answer, exactlyOne ? correct == 1 : correct >= 1));
        }
        else
        {
            items.Add(new ChecklistItem(Numeric, question.HasNumericAnswer));
        }

        items.Add(new ChecklistItem(Solution, !RichTextRules.IsBlank(question.SolutionHtml)));
        return items;
    }

    /// <summary>The ids of the items that are not done yet.</summary>
    public static IReadOnlyList<string> Missing(ChecklistInput question) =>
        For(question).Where(item => !item.Done).Select(item => item.Id).ToList();
}
