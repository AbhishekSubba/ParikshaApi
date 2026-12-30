namespace Pariksha.Domain.Assessment;

/// <summary>A section as it stands in a draft: how many questions it needs and has.</summary>
public sealed record SectionProgress(string Name, int QuestionCount, int AddedCount, int? DurationMinutes);

/// <summary>What the readiness check looks at. It is a plain record, so it can be built from a request or from the database.</summary>
public sealed record ReadinessInput(
    string Name,
    Guid? SeriesId,
    int DurationMinutes,
    int LanguageCount,
    string TimingMode,
    IReadOnlyList<SectionProgress> Sections);

/// <summary>
/// Everything that stops a test from being sent for checking, in the words the React app shows. An empty list means the
/// test is ready. The same rules as the builder's testBlockers, so the screen and the server agree. When it opens is not part of
/// it: that is chosen after the test is approved.
/// </summary>
public static class TestReadiness
{
    public static IReadOnlyList<string> Blockers(ReadinessInput input)
    {
        var blockers = new List<string>();

        if (string.IsNullOrWhiteSpace(input.Name))
        {
            blockers.Add("Give the test a name.");
        }

        if (input.SeriesId is null)
        {
            blockers.Add("Choose the test series this test belongs to.");
        }

        if (input.DurationMinutes < TestLimits.MinDurationMinutes)
        {
            blockers.Add($"Enter a duration of at least {TestLimits.MinDurationMinutes} minutes.");
        }

        if (input.LanguageCount == 0)
        {
            blockers.Add("Choose at least one language.");
        }

        if (input.TimingMode == TimingModes.Sectional)
        {
            foreach (var section in input.Sections.Where(section => section.DurationMinutes is null or < 1))
            {
                blockers.Add($"Set a time limit for {section.Name}.");
            }
        }

        var shortSections = input.Sections.Where(section => section.AddedCount < section.QuestionCount).ToList();
        if (shortSections.Count > 0)
        {
            var missing = shortSections.Sum(section => section.QuestionCount - section.AddedCount);
            var where = shortSections.Count == 1 ? $"{shortSections[0].Name} " : string.Empty;
            blockers.Add($"Add {missing} more {where}{(missing == 1 ? "question" : "questions")} to finish this test.");
        }

        return blockers;
    }

    public static bool IsReady(ReadinessInput input) => Blockers(input).Count == 0;
}
