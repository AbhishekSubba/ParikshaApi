using Pariksha.Application.Dtos;
using Pariksha.Application.Imports;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Tests;

internal static class ContentTestData
{
    public static readonly Guid PhysicsId = Guid.Parse("00000000-0000-7000-8000-000000000a01");
    public static readonly Guid MathsId = Guid.Parse("00000000-0000-7000-8000-000000000a02");
    public static readonly Guid BiologyId = Guid.Parse("00000000-0000-7000-8000-000000000a03");
    public static readonly Guid MotionId = Guid.Parse("00000000-0000-7000-8000-000000000b01");
    public static readonly Guid GravitationId = Guid.Parse("00000000-0000-7000-8000-000000000b02");
    public static readonly Guid QuadraticId = Guid.Parse("00000000-0000-7000-8000-000000000b03");
    public static readonly Guid GeneticsId = Guid.Parse("00000000-0000-7000-8000-000000000b04");

    public static IReadOnlyList<TaxonomyRow> TaxonomyRows { get; } =
    [
        Row("jee", PhysicsId, "Physics", MotionId, "Laws of Motion"),
        Row("jee", PhysicsId, "Physics", GravitationId, "Gravitation"),
        Row("jee", MathsId, "Mathematics", QuadraticId, "Quadratic Equations"),
        Row("neet", BiologyId, "Biology", GeneticsId, "Genetics"),
    ];

    public static TaxonomyIndex BuildIndex() => TaxonomyIndex.From(TaxonomyRows);

    private static TaxonomyRow Row(string family, Guid subjectId, string subject, Guid topicId, string topic) =>
        new() { Family = family, SubjectId = subjectId, SubjectName = subject, TopicId = topicId, TopicName = topic };

    public static ResolvedTaxonomy Resolved(string subject = "Physics", string? topic = "Laws of Motion") =>
        new()
        {
            SubjectId = PhysicsId,
            SubjectName = subject,
            TopicId = topic is null ? null : MotionId,
            TopicName = topic,
        };

    // ---- Spreadsheet rows ----

    private static readonly IReadOnlyList<string> ValidSingleCells =
    [
        "jee", "Physics", "Laws of Motion", "single", "medium",
        "A block of mass $2$ kg is pulled with a force of $10$ N. Its acceleration is:",
        "2 m/s²", "5 m/s²", "8 m/s²", "12 m/s²", "B", "", "",
        "Acceleration is force divided by mass.",
        "", "", "", "", "",
    ];

    /// <summary>A sheet row that passes every check. Pass (column, value) pairs to change some cells.</summary>
    public static IReadOnlyList<string> SheetRow(params (string Column, string Value)[] changes)
    {
        var cells = ValidSingleCells.ToArray();
        var header = QuestionSheetTemplate.Header.ToList();
        foreach (var (column, value) in changes)
        {
            cells[header.IndexOf(column)] = value;
        }

        return cells;
    }

    public static IReadOnlyList<IReadOnlyList<string>> Sheet(params IReadOnlyList<string>[] rows) =>
        new IReadOnlyList<string>[] { QuestionSheetTemplate.Header }.Concat(rows).ToList();

    // ---- Questions ----

    public static QuestionInputDto ValidSingle() => new()
    {
        Exam = "jee",
        Subject = "Physics",
        Topic = "Laws of Motion",
        Type = "single",
        Difficulty = "medium",
        Stem = new RichTextDto { Html = "<p>A block of mass 2 kg is pulled with a force of 10 N.</p>" },
        Options =
        [
            new QuestionOptionDto { Key = "A", Text = new RichTextDto { Html = "<p>2 m/s²</p>" } },
            new QuestionOptionDto { Key = "B", Text = new RichTextDto { Html = "<p>5 m/s²</p>" } },
            new QuestionOptionDto { Key = "C", Text = new RichTextDto { Html = "<p>8 m/s²</p>" } },
            new QuestionOptionDto { Key = "D", Text = new RichTextDto { Html = "<p>12 m/s²</p>" } },
        ],
        CorrectKeys = ["B"],
        Solution = new RichTextDto { Html = "<p>a = F / m</p>" },
        Marking = new MarkingSchemeDto { Correct = 4, Wrong = -1 },
    };

    public static SaveQuestionRequest Save(QuestionInputDto? question = null, string status = "published") =>
        new() { Question = question ?? ValidSingle(), Status = status };

    /// <summary>A saved single-answer question whose correct option is B, as the editor would load it.</summary>
    public static QuestionRecord SavedSingle(Guid? id = null) => new()
    {
        Id = id ?? Guid.CreateVersion7(),
        QuestionNo = 10482,
        Family = "jee",
        SubjectName = "Physics",
        TopicName = "Laws of Motion",
        Type = "single",
        Difficulty = "medium",
        StemHtml = "<p>A block of mass 2 kg is pulled with a force of 10 N.</p>",
        SolutionHtml = "<p>a = F / m</p>",
        MarksCorrect = 4,
        MarksLost = 1,
        Status = "published",
        UpdatedOn = new DateOnly(2026, 12, 4),
        CreatedByName = "Rajesh Kulkarni",
        Options =
            """
            [{"key":"A","html":"<p>2 m/s²</p>","correct":false},
             {"key":"B","html":"<p>5 m/s²</p>","correct":true},
             {"key":"C","html":"<p>8 m/s²</p>","correct":false},
             {"key":"D","html":"<p>12 m/s²</p>","correct":false}]
            """,
    };
}
