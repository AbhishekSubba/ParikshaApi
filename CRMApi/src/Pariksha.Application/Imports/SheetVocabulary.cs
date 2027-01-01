using System.Text;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Imports;

/// <summary>The words a sheet may use for an exam, a type or a difficulty. The same lists as the React importer.</summary>
public static class SheetVocabulary
{
    /// <summary>Lower case letters and digits only, so "JEE Main", "jee-main" and "JEEMain" are the same.</summary>
    public static string Normal(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            var lower = char.ToLowerInvariant(c);
            if (lower is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                builder.Append(lower);
            }
        }

        return builder.ToString();
    }

    public static readonly IReadOnlyDictionary<string, string> ExamNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["jee"] = ExamFamilies.Jee,
        ["jeemain"] = ExamFamilies.Jee,
        ["jeeadvanced"] = ExamFamilies.Jee,
        ["neet"] = ExamFamilies.Neet,
        ["neetug"] = ExamFamilies.Neet,
        ["upsc"] = ExamFamilies.Upsc,
        ["upscprelims"] = ExamFamilies.Upsc,
        ["ssc"] = ExamFamilies.Ssc,
        ["ssccgl"] = ExamFamilies.Ssc,
        ["banking"] = ExamFamilies.Banking,
        ["bank"] = ExamFamilies.Banking,
        ["bankpo"] = ExamFamilies.Banking,
        ["bankclerk"] = ExamFamilies.Banking,
        ["sscchsl"] = ExamFamilies.Ssc,
        ["railway"] = ExamFamilies.Ssc,
        ["rrbntpc"] = ExamFamilies.Ssc,
    };

    public static readonly IReadOnlyDictionary<string, string> TypeNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["single"] = QuestionTypes.Single,
        ["singlecorrect"] = QuestionTypes.Single,
        ["mcq"] = QuestionTypes.Single,
        ["multiple"] = QuestionTypes.Multiple,
        ["multiplecorrect"] = QuestionTypes.Multiple,
        ["numerical"] = QuestionTypes.Numerical,
        ["numeric"] = QuestionTypes.Numerical,
        ["integer"] = QuestionTypes.Numerical,
    };

    public static readonly IReadOnlyDictionary<string, string> DifficultyNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["easy"] = Difficulties.Easy,
        ["medium"] = Difficulties.Medium,
        ["hard"] = Difficulties.Hard,
    };

    /// <summary>Words people use that are not one of the three, and the one they probably mean.</summary>
    public static readonly IReadOnlyDictionary<string, string> DifficultyAliases = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["tough"] = "Hard",
        ["difficult"] = "Hard",
        ["moderate"] = "Medium",
        ["average"] = "Medium",
        ["simple"] = "Easy",
    };
}
