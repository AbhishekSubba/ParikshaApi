using Pariksha.Domain.Content;

namespace Pariksha.Domain.Assessment;

/// <summary>One section of a paper that was really set: one subject, one type of question, one way of marking.</summary>
/// <param name="MaxAttempt">For "answer any 5 of 10": how many answers count. Null when all of them do.</param>
public sealed record PaperSection(string Name, string Subject, int QuestionCount, string QuestionType, MarkingPattern Marking, int? MaxAttempt = null);

/// <summary>
/// The shape of a paper of an earlier year, with the marks printed on that paper. PaperNo is null when the year had one
/// pattern for every sitting. The same templates as the React app's config/pastPapers.ts: change the two together.
/// </summary>
public sealed record PaperTemplate(string Code, string ExamCode, int Year, int? PaperNo, int DurationMinutes, IReadOnlyList<PaperSection> Sections)
{
    public int TotalQuestions => Sections.Sum(section => section.QuestionCount);

    public decimal TotalMarks => Sections.Sum(section => (section.MaxAttempt ?? section.QuestionCount) * section.Marking.Correct);
}

/// <summary>
/// The papers of earlier years. Every line was read from the instructions printed on the official paper. A year is not here
/// when its paper prints no marking, or when nobody has read it on an official paper yet.
/// </summary>
public static class PaperTemplates
{
    private sealed record Block(string Type, int Count, MarkingPattern Marking, int? MaxAttempt = null);

    private static readonly string[] PhysicsFirst = ["Physics", "Chemistry", "Mathematics"];
    private static readonly string[] MathematicsFirst = ["Mathematics", "Physics", "Chemistry"];

    public static IReadOnlyList<PaperTemplate> All { get; } =
    [
        Advanced(2016, 1, PhysicsFirst, Single(5), Multiple(8), Numerical(5, 3)),
        Advanced(2016, 2, PhysicsFirst, Single(6), Multiple(8), Single(4, 3, 0)),
        Advanced(2017, 1, PhysicsFirst, Multiple(7), Numerical(5, 3), Single(6)),
        Advanced(2017, 2, PhysicsFirst, Single(7), Multiple(7), Single(4, 3, 0)),
        Advanced(2018, 1, PhysicsFirst, Multiple(6), Numerical(8, 3), Single(4)),
        Advanced(2018, 2, PhysicsFirst, Multiple(6), Numerical(8, 3), Single(4)),
        Advanced(2019, 1, PhysicsFirst, Single(4), Multiple(8, 1), Numerical(6, 3)),
        Advanced(2019, 2, PhysicsFirst, Multiple(8, 1), Numerical(6, 3), Single(4)),
        Advanced(2020, 1, PhysicsFirst, Single(6), Multiple(6), Numerical(6, 4)),
        Advanced(2020, 2, PhysicsFirst, Numerical(6, 3, 1), Multiple(6), Numerical(6, 4)),
        Advanced(2021, 1, PhysicsFirst, Single(4), Numerical(6, 2), Multiple(6), Numerical(3, 4)),
        Advanced(2021, 2, PhysicsFirst, Multiple(6), Numerical(6, 2), Single(4), Numerical(3, 4)),
        Advanced(2022, 1, MathematicsFirst, Numerical(8, 3), Multiple(6), Single(4)),
        Advanced(2022, 2, MathematicsFirst, Numerical(8, 3, 1), Multiple(6), Single(4)),
        Advanced(2023, 1, MathematicsFirst, Multiple(3), Single(4), Numerical(6, 4), Single(4)),
        Advanced(2023, 2, MathematicsFirst, Single(4), Multiple(3), Numerical(6, 4), Numerical(4, 3)),
        Advanced(2024, 1, MathematicsFirst, Single(4), Multiple(3), Numerical(6, 4), Single(4)),
        Advanced(2024, 2, MathematicsFirst, Single(4), Multiple(3), Numerical(6, 4), Numerical(4, 3)),
        Advanced(2025, 1, MathematicsFirst, Single(4), Multiple(3), Numerical(6, 4), Single(3, 4)),
        Advanced(2025, 2, MathematicsFirst, Single(4), Multiple(4), Numerical(8, 4)),
        Advanced(2026, 1, MathematicsFirst, Single(4), Multiple(4, 1), Numerical(4, 4), Single(4, 4)),
        Advanced(2026, 2, MathematicsFirst, Single(4), Multiple(5, 1), Numerical(5, 4), Numerical(4, 2)),
        Main(2019, Single(30, 4)),
        Main(2021, Single(20, 4), AnyOf(5, Numerical(10, 4))),
        Main(2024, Single(20, 4), AnyOf(5, Numerical(10, 4, 1))),
    ];

    /// <summary>Whether some paper of this exam marked this type of question this way.</summary>
    public static bool HasMarking(string examCode, string questionType, MarkingPattern marking) =>
        All.Any(paper => paper.ExamCode == examCode
            && paper.Sections.Any(section => section.QuestionType == questionType && section.Marking == marking));

    /// <summary>Whether some paper of this exam had a section in which only this many answers counted.</summary>
    public static bool HasLimit(string examCode, int maxAttempt) =>
        All.Any(paper => paper.ExamCode == examCode && paper.Sections.Any(section => section.MaxAttempt == maxAttempt));

    private static PaperTemplate Main(int year, params Block[] blocks) =>
        new($"jee-main-{year}", "jee-main", year, null, 180, SectionsOf(PhysicsFirst, blocks));

    private static PaperTemplate Advanced(int year, int paperNo, string[] subjects, params Block[] blocks) =>
        new($"jee-advanced-{year}-{paperNo}", "jee-advanced", year, paperNo, 180, SectionsOf(subjects, blocks));

    /// <summary>Each subject has the same sections. A paper with one section for each subject calls it by the subject alone.</summary>
    private static List<PaperSection> SectionsOf(string[] subjects, Block[] blocks) =>
        subjects
            .SelectMany(subject => blocks.Select((block, index) => new PaperSection(
                blocks.Length == 1 ? subject : $"{subject} · Section {index + 1}",
                subject,
                block.Count,
                block.Type,
                block.Marking,
                block.MaxAttempt)))
            .ToList();

    /// <summary>"Answer any N": only the first N answers count.</summary>
    private static Block AnyOf(int count, Block block) => block with { MaxAttempt = count };

    private static Block Single(int count, decimal correct = 3, decimal lost = 1) =>
        new(QuestionTypes.Single, count, new MarkingPattern(correct, lost));

    /// <summary>One or more right options: +4, and +1 for each right option when only some of them are chosen.</summary>
    private static Block Multiple(int count, decimal lost = 2) =>
        new(QuestionTypes.Multiple, count, new MarkingPattern(4, lost, 1));

    private static Block Numerical(int count, decimal correct, decimal lost = 0) =>
        new(QuestionTypes.Numerical, count, new MarkingPattern(correct, lost));
}
