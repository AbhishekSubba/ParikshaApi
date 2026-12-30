namespace Pariksha.Domain.Assessment;

/// <summary>A section as far as telling the kind of test goes: its name, how many questions it needs and the subject they come from.</summary>
public sealed record SectionShape(string Name, int QuestionCount, string? Subject = null);

/// <summary>
/// Works out whether a test is a full paper, a chapter test or a sectional test. The builder has no field for it,
/// so it follows from the sections:
/// every section of the exam's paper present is a full test; one section with all of its questions is a sectional
/// test; one section with fewer questions, or a section the paper does not have, is a chapter test; some but not
/// all of the paper's sections is a sectional test. A subject split into several sections, as in the papers of earlier years,
/// counts as that subject's section.
/// </summary>
public static class TestKindClassifier
{
    public static string Classify(ExamPattern pattern, IReadOnlyList<SectionShape> sections)
    {
        if (sections.Count == 0)
        {
            return TestKinds.Full;
        }

        var coversPaper = pattern.Sections.All(known => sections.Any(section => Same(known.Name, section.Name)) || IsSplit(known, sections));
        if (coversPaper)
        {
            return TestKinds.Full;
        }

        if (sections.Count > 1)
        {
            return TestKinds.Sectional;
        }

        var only = sections[0];
        var match = pattern.Sections.FirstOrDefault(known => Same(known.Name, only.Name));
        if (match is null)
        {
            return TestKinds.Chapter;
        }

        return only.QuestionCount >= match.QuestionCount ? TestKinds.Sectional : TestKinds.Chapter;
    }

    private static bool IsSplit(SectionPattern known, IReadOnlyList<SectionShape> sections) =>
        sections.Count(section => section.Subject is not null && Same(known.Subject, section.Subject)) > 1;

    private static bool Same(string left, string right) =>
        string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
}
