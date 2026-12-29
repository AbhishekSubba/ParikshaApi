namespace Pariksha.Domain.Assessment;

/// <summary>A section as far as telling the kind of test goes: its name and how many questions it needs.</summary>
public sealed record SectionShape(string Name, int QuestionCount);

/// <summary>
/// Works out whether a test is a full paper, a chapter test or a sectional test. The builder has no field for it,
/// so it follows from the sections:
/// every section of the exam's paper present is a full test; one section with all of its questions is a sectional
/// test; one section with fewer questions, or a section the paper does not have, is a chapter test; some but not
/// all of the paper's sections is a sectional test.
/// </summary>
public static class TestKindClassifier
{
    public static string Classify(ExamPattern pattern, IReadOnlyList<SectionShape> sections)
    {
        if (sections.Count == 0)
        {
            return TestKinds.Full;
        }

        var coversPaper = pattern.Sections.All(known => sections.Any(section => Same(known.Name, section.Name)));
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

    private static bool Same(string left, string right) =>
        string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
}
