namespace Pariksha.Domain.Content;

/// <summary>The five exam groups. The same words as the React app's ExamFamily.</summary>
public static class ExamFamilies
{
    public const string Jee = "jee";
    public const string Neet = "neet";
    public const string Upsc = "upsc";
    public const string Ssc = "ssc";
    public const string Banking = "banking";

    /// <summary>In the order the React app shows them.</summary>
    public static readonly IReadOnlyList<string> All = [Jee, Neet, Upsc, Ssc, Banking];

    public static bool IsValid(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);

    public static string Label(string family) => family switch
    {
        Jee => "JEE",
        Neet => "NEET",
        Upsc => "UPSC",
        Ssc => "SSC",
        Banking => "Banking",
        _ => family,
    };
}

public static class QuestionTypes
{
    public const string Single = "single";
    public const string Multiple = "multiple";
    public const string Numerical = "numerical";
    public const string Passage = "passage";

    public static readonly IReadOnlyList<string> All = [Single, Multiple, Numerical, Passage];

    public static bool IsValid(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);

    /// <summary>Everything except a numerical question has options to choose from.</summary>
    public static bool UsesOptions(string type) => type != Numerical;
}

public static class Difficulties
{
    public const string Easy = "easy";
    public const string Medium = "medium";
    public const string Hard = "hard";

    public static readonly IReadOnlyList<string> All = [Easy, Medium, Hard];

    public static bool IsValid(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

public static class QuestionStatuses
{
    public const string Draft = "draft";
    public const string Published = "published";
    public const string Archived = "archived";

    public static readonly IReadOnlyList<string> All = [Draft, Published, Archived];

    public static bool IsValid(string? value) => value is not null && All.Contains(value, StringComparer.Ordinal);
}

/// <summary>The options of a question, always A to D. The database allows up to F, the editor uses four.</summary>
public static class OptionKeys
{
    public static readonly IReadOnlyList<string> Standard = ["A", "B", "C", "D"];
}

/// <summary>What a question is worth when the sheet or the editor does not say. The same table as the React app's markingFor.</summary>
public static class MarkingDefaults
{
    /// <summary>Marks for a right answer, and marks lost for a wrong one (a positive number).</summary>
    public static (decimal Correct, decimal Lost) For(string family, string type)
    {
        // A passage question is marked like a single-answer one.
        var kind = type == QuestionTypes.Passage ? QuestionTypes.Single : type;

        return (family, kind) switch
        {
            (ExamFamilies.Jee, QuestionTypes.Multiple) => (4m, 2m),
            (ExamFamilies.Jee, QuestionTypes.Numerical) => (4m, 0m),
            (ExamFamilies.Jee, _) => (4m, 1m),
            (ExamFamilies.Neet, QuestionTypes.Numerical) => (4m, 0m),
            (ExamFamilies.Neet, _) => (4m, 1m),
            (ExamFamilies.Upsc, QuestionTypes.Numerical) => (2m, 0m),
            (ExamFamilies.Upsc, _) => (2m, 0.67m),
            (ExamFamilies.Ssc, QuestionTypes.Numerical) => (2m, 0m),
            (ExamFamilies.Ssc, _) => (2m, 0.5m),
            (ExamFamilies.Banking, QuestionTypes.Numerical) => (1m, 0m),
            (ExamFamilies.Banking, _) => (1m, 0.25m),
            _ => (1m, 0.25m),
        };
    }
}

public static class ImportKinds
{
    public const string Questions = "questions";
    public const string Students = "students";
    public const string Leads = "leads";

    public static bool IsValid(string? value) => value is Questions or Students or Leads;
}

public static class ImportStatuses
{
    public const string Previewed = "previewed";
    public const string Processing = "processing";
    public const string Completed = "completed";
    public const string Failed = "failed";
    public const string Cancelled = "cancelled";
}
