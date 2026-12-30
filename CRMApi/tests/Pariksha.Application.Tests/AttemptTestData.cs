using Pariksha.Domain.Attempts;
using static Pariksha.Application.Tests.AssessmentTestData;

namespace Pariksha.Application.Tests;

/// <summary>Shared builders for the Module 4 tests (attempts).</summary>
internal static class AttemptTestData
{
    public static readonly Guid AttemptId = Guid.Parse("00000000-0000-7000-8000-000000000f01");
    public static readonly Guid SectionOne = Guid.Parse("00000000-0000-7000-8000-000000000f11");
    public static readonly Guid SectionTwo = Guid.Parse("00000000-0000-7000-8000-000000000f12");
    public static readonly Guid PassageId = Guid.Parse("00000000-0000-7000-8000-000000000f21");

    public static Guid QuestionId(int number) => Guid.Parse($"00000000-0000-7000-8000-0000000002{number:00}");

    public static AttemptRecord Attempt(
        string status = AttemptStatuses.InProgress,
        DateTimeOffset? deadline = null,
        int graceSeconds = 10,
        bool shuffleQuestions = false,
        bool shuffleOptions = false,
        long seed = 1234,
        string language = "en") => new()
        {
            AttemptId = AttemptId,
            TestId = TestId,
            StudentId = StudentId,
            TestName = "JEE Main 2027 · Full Test 01",
            SeriesLabel = "JEE Main 2027 Test Series",
            Status = status,
            Language = language,
            StartedAt = Now.AddMinutes(-30),
            DeadlineAt = deadline ?? Now.AddMinutes(150),
            SubmittedAt = status == AttemptStatuses.Submitted ? Now.AddMinutes(-1) : null,
            AttemptNo = 1,
            DurationMinutes = 180,
            TimingMode = "overall",
            TabSwitchCount = 1,
            WarnOnTabSwitch = true,
            TabSwitchLimit = 3,
            ShuffleQuestions = shuffleQuestions,
            ShuffleOptions = shuffleOptions,
            SubmitGraceSeconds = graceSeconds,
            PaperSeed = seed,
        };

    public static AttemptBriefRecord Brief(
        string status = "live",
        DateTimeOffset? opensAt = null,
        int attemptsUsed = 0,
        int maxAttempts = 2,
        int totalQuestions = 6,
        Guid? running = null,
        Guid? last = null,
        string[]? languages = null) => new()
        {
            TestId = TestId,
            Name = "JEE Main 2027 · Full Test 01",
            Status = status,
            SeriesLabel = "JEE Main 2027 Test Series",
            OpensAt = opensAt ?? Now.AddHours(-1),
            ClosesAt = Now.AddHours(2),
            DurationMinutes = 180,
            TotalQuestions = totalQuestions,
            TotalMarks = 24,
            TimingMode = "overall",
            WarnOnTabSwitch = true,
            TabSwitchLimit = 3,
            Languages = languages ?? ["en", "hi"],
            MaxAttempts = maxAttempts,
            WindowState = "open",
            AttemptsUsed = attemptsUsed,
            RunningAttemptId = running,
            LastAttemptId = last,
        };

    /// <summary>The option html is "q{number}-{key}", so a test can tell which of the author's options sits where.</summary>
    public static PaperRow Row(
        int number,
        Guid sectionId,
        int sectionOrder,
        int displayOrder,
        string type = "single",
        Guid? passageId = null,
        string sectionName = "Physics",
        decimal correct = 4,
        decimal negative = 1,
        decimal? partial = null,
        string? figureUrl = null) => new()
        {
            SectionId = sectionId,
            SectionName = sectionName,
            SectionOrder = sectionOrder,
            DisplayOrder = displayOrder,
            QuestionId = QuestionId(number),
            Type = type,
            StemHtml = $"<p>Question {number}</p>",
            PassageId = passageId,
            PassageTitle = passageId is null ? null : "The passage",
            PassageHtml = passageId is null ? null : "<p>Read this first</p>",
            FigureUrl = figureUrl,
            FigureAlt = figureUrl is null ? null : "A figure",
            FigureCaption = null,
            Options = $$"""[{"key":"A","html":"q{{number}}-A"},{"key":"B","html":"q{{number}}-B"},{"key":"C","html":"q{{number}}-C"},{"key":"D","html":"q{{number}}-D"}]""",
            MarksCorrect = correct,
            MarksNegative = negative,
            PartialPerOption = partial,
        };

    /// <summary>Six questions: three in Physics (single, multiple, numerical), then three in Chemistry (two on a passage, one single).</summary>
    public static List<PaperRow> Paper() =>
    [
        Row(1, SectionOne, 1, 1, "single"),
        Row(2, SectionOne, 1, 2, "multiple", correct: 4, negative: 2, partial: 1),
        Row(3, SectionOne, 1, 3, "numerical", negative: 0),
        Row(4, SectionTwo, 2, 1, "passage", PassageId, "Chemistry", correct: 3),
        Row(5, SectionTwo, 2, 2, "passage", PassageId, "Chemistry", correct: 3),
        Row(6, SectionTwo, 2, 3, "single", sectionName: "Chemistry", figureUrl: "https://example.in/figure.png"),
    ];

    public static MarkingRecord Marking(string type, decimal correct, decimal negative, decimal? partial = null, int order = 1, Guid? section = null) => new()
    {
        SectionId = section ?? SectionOne,
        SectionOrder = 1,
        DisplayOrder = order,
        QuestionId = Guid.NewGuid(),
        Type = type,
        MarksCorrect = correct,
        MarksNegative = negative,
        PartialPerOption = partial,
    };
}
