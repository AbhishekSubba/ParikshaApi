using Pariksha.Domain.Content;

namespace Pariksha.Domain.Assessment;

/// <summary>One section of an exam paper, as the pattern lays it out.</summary>
/// <param name="Name">What the paper calls the section, for example "Quantitative Aptitude".</param>
/// <param name="Subject">The question bank subject whose questions go in it, or "General Studies" for any.</param>
public sealed record SectionPattern(string Name, string Subject, int QuestionCount, int? DurationMinutes);

/// <summary>
/// Marks for one question type. Lost is a positive number of marks taken off, or 0. PartialPerOption is what each right option
/// earns when only some of the right ones are chosen, for a type with more than one right option. Null means no partial marks.
/// </summary>
public sealed record MarkingPattern(decimal Correct, decimal Lost, decimal? PartialPerOption = null);

/// <summary>
/// An exam paper's shape: duration, sections and marking. The same nine patterns as the React app's
/// config/exams.ts, so a test built here is the test the builder shows. A teacher can still change the
/// duration, the languages and the number of questions for one test.
/// </summary>
public sealed class ExamPattern
{
    public required string Code { get; init; }
    public required string Family { get; init; }

    /// <summary>For text such as "Papers in the JEE Main pattern".</summary>
    public required string ShortName { get; init; }

    public required int DurationMinutes { get; init; }
    public required int TotalQuestions { get; init; }
    public required decimal TotalMarks { get; init; }
    public required string TimingMode { get; init; }
    public required IReadOnlyList<SectionPattern> Sections { get; init; }

    /// <summary>The marking of each question type the paper uses. A type that is not here is marked by <see cref="MarkingDefaults"/>.</summary>
    public required IReadOnlyDictionary<string, MarkingPattern> Marking { get; init; }

    public required IReadOnlyList<string> Languages { get; init; }

    /// <summary>
    /// How a single-answer question is marked in the exam's second stage (SSC Tier 2), which has no pattern of its own. A section
    /// may be marked this way; a new test still starts with <see cref="Marking"/>. The React app's tier2Marking.
    /// </summary>
    public MarkingPattern? Tier2Marking { get; init; }

    /// <summary>The marking for a type: the pattern's own, or the family's default for a type the paper does not use.</summary>
    public MarkingPattern MarkingFor(string type)
    {
        var kind = type == QuestionTypes.Passage ? QuestionTypes.Single : type;
        if (Marking.TryGetValue(kind, out var own))
        {
            return own;
        }

        var (correct, lost) = MarkingDefaults.For(Family, kind);
        return new MarkingPattern(correct, lost);
    }
}

public static class ExamPatterns
{
    /// <summary>UPSC has one General Studies section that takes questions from every UPSC subject.</summary>
    public const string GeneralStudies = "General Studies";

    private static readonly IReadOnlyList<string> BothLanguages = [TestLanguages.English, TestLanguages.Hindi];

    /// <summary>
    /// The names the exam papers use for a subject, and the name the question bank gives the same subject. Static fields start up in the order
    /// they are written, so this one stays above ByCode: Build() reads it.
    /// </summary>
    private static readonly Dictionary<string, string> BankSubjectBySectionName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["General Intelligence and Reasoning"] = "Reasoning",
        ["Reasoning Ability"] = "Reasoning",
        ["General Awareness"] = "General awareness",
        ["Quantitative Aptitude"] = "Quantitative aptitude",
        ["English Comprehension"] = "English",
        ["English Language"] = "English",
    };

    private static readonly Dictionary<string, ExamPattern> ByCode = Build().ToDictionary(pattern => pattern.Code, StringComparer.Ordinal);

    public static IReadOnlyCollection<ExamPattern> All => ByCode.Values;

    public static bool IsKnown(string? code) => code is not null && ByCode.ContainsKey(code);

    public static ExamPattern? Find(string? code) => code is not null && ByCode.TryGetValue(code, out var pattern) ? pattern : null;

    public static string BankSubjectFor(string sectionName) =>
        BankSubjectBySectionName.TryGetValue(sectionName.Trim(), out var subject) ? subject : sectionName.Trim();

    /// <summary>Whether a question of this subject can go into a section that takes that subject.</summary>
    public static bool SectionAccepts(string sectionSubject, string questionSubject) =>
        string.Equals(sectionSubject, GeneralStudies, StringComparison.OrdinalIgnoreCase)
        || string.Equals(sectionSubject, questionSubject, StringComparison.OrdinalIgnoreCase);

    private static SectionPattern Section(string family, string name, int count, int? minutes = null) =>
        new(name, family == ExamFamilies.Upsc ? GeneralStudies : BankSubjectFor(name), count, minutes);

    private static IEnumerable<ExamPattern> Build()
    {
        yield return new ExamPattern
        {
            Code = "jee-main",
            ShortName = "JEE Main",
            Family = ExamFamilies.Jee,
            DurationMinutes = 180,
            TotalQuestions = 75,
            TotalMarks = 300,
            TimingMode = TimingModes.Overall,
            Sections =
            [
                Section(ExamFamilies.Jee, "Physics", 25),
                Section(ExamFamilies.Jee, "Chemistry", 25),
                Section(ExamFamilies.Jee, "Mathematics", 25),
            ],
            Marking = new Dictionary<string, MarkingPattern>
            {
                [QuestionTypes.Single] = new(4, 1),
                [QuestionTypes.Numerical] = new(4, 1),
            },
            Languages = BothLanguages,
        };

        yield return new ExamPattern
        {
            Code = "jee-advanced",
            ShortName = "JEE Advanced",
            Family = ExamFamilies.Jee,
            DurationMinutes = 180,
            TotalQuestions = 54,
            TotalMarks = 198,
            TimingMode = TimingModes.Overall,
            Sections =
            [
                Section(ExamFamilies.Jee, "Physics", 18),
                Section(ExamFamilies.Jee, "Chemistry", 18),
                Section(ExamFamilies.Jee, "Mathematics", 18),
            ],
            Marking = new Dictionary<string, MarkingPattern>
            {
                [QuestionTypes.Single] = new(3, 1),
                [QuestionTypes.Multiple] = new(4, 2, 1),
                [QuestionTypes.Numerical] = new(4, 0),
            },
            Languages = BothLanguages,
        };

        yield return new ExamPattern
        {
            Code = "neet-ug",
            ShortName = "NEET UG",
            Family = ExamFamilies.Neet,
            DurationMinutes = 180,
            TotalQuestions = 180,
            TotalMarks = 720,
            TimingMode = TimingModes.Overall,
            Sections =
            [
                Section(ExamFamilies.Neet, "Physics", 45),
                Section(ExamFamilies.Neet, "Chemistry", 45),
                Section(ExamFamilies.Neet, "Botany", 45),
                Section(ExamFamilies.Neet, "Zoology", 45),
            ],
            Marking = new Dictionary<string, MarkingPattern> { [QuestionTypes.Single] = new(4, 1) },
            Languages = BothLanguages,
        };

        yield return new ExamPattern
        {
            Code = "upsc-prelims",
            ShortName = "UPSC Prelims",
            Family = ExamFamilies.Upsc,
            DurationMinutes = 120,
            TotalQuestions = 100,
            TotalMarks = 200,
            TimingMode = TimingModes.Overall,
            Sections = [Section(ExamFamilies.Upsc, GeneralStudies, 100)],
            Marking = new Dictionary<string, MarkingPattern> { [QuestionTypes.Single] = new(2, 0.67m) },
            Languages = BothLanguages,
        };

        yield return new ExamPattern
        {
            Code = "ssc-cgl",
            ShortName = "SSC CGL",
            Family = ExamFamilies.Ssc,
            DurationMinutes = 60,
            TotalQuestions = 100,
            TotalMarks = 200,
            TimingMode = TimingModes.Overall,
            Sections =
            [
                Section(ExamFamilies.Ssc, "General Intelligence and Reasoning", 25),
                Section(ExamFamilies.Ssc, "General Awareness", 25),
                Section(ExamFamilies.Ssc, "Quantitative Aptitude", 25),
                Section(ExamFamilies.Ssc, "English Comprehension", 25),
            ],
            Marking = new Dictionary<string, MarkingPattern> { [QuestionTypes.Single] = new(2, 0.5m) },
            Tier2Marking = new(3, 1),
            Languages = BothLanguages,
        };

        yield return new ExamPattern
        {
            Code = "bank-po",
            ShortName = "Bank PO",
            Family = ExamFamilies.Banking,
            DurationMinutes = 60,
            TotalQuestions = 100,
            TotalMarks = 100,
            TimingMode = TimingModes.Sectional,
            Sections =
            [
                Section(ExamFamilies.Banking, "English Language", 30, 20),
                Section(ExamFamilies.Banking, "Quantitative Aptitude", 35, 20),
                Section(ExamFamilies.Banking, "Reasoning Ability", 35, 20),
            ],
            Marking = new Dictionary<string, MarkingPattern> { [QuestionTypes.Single] = new(1, 0.25m) },
            Languages = BothLanguages,
        };

        yield return new ExamPattern
        {
            Code = "ssc-chsl",
            ShortName = "SSC CHSL",
            Family = ExamFamilies.Ssc,
            DurationMinutes = 60,
            TotalQuestions = 100,
            TotalMarks = 200,
            TimingMode = TimingModes.Overall,
            Sections =
            [
                Section(ExamFamilies.Ssc, "General Intelligence and Reasoning", 25),
                Section(ExamFamilies.Ssc, "General Awareness", 25),
                Section(ExamFamilies.Ssc, "Quantitative Aptitude", 25),
                Section(ExamFamilies.Ssc, "English Language", 25),
            ],
            Marking = new Dictionary<string, MarkingPattern> { [QuestionTypes.Single] = new(2, 0.5m) },
            Tier2Marking = new(3, 1),
            Languages = BothLanguages,
        };

        yield return new ExamPattern
        {
            Code = "bank-clerk",
            ShortName = "Bank Clerk",
            Family = ExamFamilies.Banking,
            DurationMinutes = 60,
            TotalQuestions = 100,
            TotalMarks = 100,
            TimingMode = TimingModes.Sectional,
            Sections =
            [
                Section(ExamFamilies.Banking, "English Language", 30, 20),
                Section(ExamFamilies.Banking, "Quantitative Aptitude", 35, 20),
                Section(ExamFamilies.Banking, "Reasoning Ability", 35, 20),
            ],
            Marking = new Dictionary<string, MarkingPattern> { [QuestionTypes.Single] = new(1, 0.25m) },
            Languages = BothLanguages,
        };

        yield return new ExamPattern
        {
            Code = "rrb-ntpc",
            ShortName = "RRB NTPC",
            Family = ExamFamilies.Ssc,
            DurationMinutes = 90,
            TotalQuestions = 100,
            TotalMarks = 100,
            TimingMode = TimingModes.Overall,
            Sections =
            [
                Section(ExamFamilies.Ssc, "General Awareness", 40),
                // Railway papers call it Mathematics; the SSC question bank calls the subject Quantitative aptitude.
                new SectionPattern("Mathematics", "Quantitative aptitude", 30, null),
                Section(ExamFamilies.Ssc, "General Intelligence and Reasoning", 30),
            ],
            Marking = new Dictionary<string, MarkingPattern> { [QuestionTypes.Single] = new(1, 0.33m) },
            Languages = BothLanguages,
        };
    }
}
