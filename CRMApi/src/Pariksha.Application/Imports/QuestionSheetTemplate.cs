namespace Pariksha.Application.Imports;

/// <summary>The layout of a question sheet: the column names and two sample rows. The same as the React app's template.</summary>
public static class QuestionSheetTemplate
{
    public static readonly IReadOnlyList<string> Header =
    [
        "Exam",
        "Subject",
        "Topic",
        "Type",
        "Difficulty",
        "Question text",
        "Option A",
        "Option B",
        "Option C",
        "Option D",
        "Correct answer",
        "Numeric answer",
        "Tolerance",
        "Solution",
        "Marks",
        "Negative marks",
        "Image URL",
        "Also accept",
        "Marks to all",
    ];

    /// <summary>The header followed by two sample rows.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> Rows { get; } =
    [
        Header,
        [
            "jee", "Physics", "Laws of Motion", "single", "medium",
            "A block of mass $2$ kg is pulled with a force of $10$ N on a smooth floor. Its acceleration is:",
            "2 m/s²", "5 m/s²", "8 m/s²", "12 m/s²", "B", "", "",
            "Acceleration is force divided by mass: $a = \\frac{F}{m} = \\frac{10}{2} = 5$ m/s².",
            "", "", "", "", "",
        ],
        [
            "jee", "Mathematics", "Quadratic Equations", "numerical", "easy",
            "The sum of the roots of $x^2 - 7x + 12 = 0$ is",
            "", "", "", "", "", "7", "0",
            "The sum of the roots is $-\\frac{b}{a} = 7$.",
            "4", "0", "", "", "",
        ],
    ];
}
