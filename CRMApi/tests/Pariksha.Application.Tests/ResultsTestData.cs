using Pariksha.Domain.Results;

namespace Pariksha.Application.Tests;

/// <summary>Shared builders for the Module 5 tests (results).</summary>
internal static class ResultsTestData
{
    public static readonly Guid QuestionOne = Guid.Parse("00000000-0000-7000-8000-000000000301");
    public static readonly Guid QuestionTwo = Guid.Parse("00000000-0000-7000-8000-000000000302");
    public static readonly Guid SectionId = Guid.Parse("00000000-0000-7000-8000-000000000c01");
    public static readonly Guid CorrectionId = Guid.Parse("00000000-0000-7000-8000-000000000aa1");

    /// <summary>Two single-answer questions whose right answer is B.</summary>
    public static IReadOnlyList<ResultKeyRow> Key() =>
    [
        KeyRow(QuestionOne, 1),
        KeyRow(QuestionTwo, 2),
    ];

    public static ResultKeyRow KeyRow(Guid questionId, int order) => new()
    {
        SectionId = SectionId,
        SectionOrder = 1,
        SectionName = "Physics",
        DisplayOrder = order,
        QuestionId = questionId,
        Type = ScoredQuestionTypes.Single,
        MarksCorrect = 4,
        MarksNegative = 1,
        MarksUnattempted = 0,
        Subject = "Physics",
        Topic = "Laws of Motion",
        Difficulty = "medium",
        Options = """[{"key":"A","correct":false},{"key":"B","correct":true},{"key":"C","correct":false},{"key":"D","correct":false}]""",
    };
}
