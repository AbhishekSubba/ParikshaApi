using Pariksha.Application.Dtos;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Catalog;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Tests;

/// <summary>A draft that passes every check, and the questions it names.</summary>
internal sealed record CompleteTest(TestDraftDto Draft, IReadOnlyList<QuestionInfo> Questions);

/// <summary>Shared builders for the Module 3 tests (tests, series and access).</summary>
internal static class AssessmentTestData
{
    public static readonly Guid SeriesId = Guid.Parse("00000000-0000-7000-8000-000000000d01");
    public static readonly Guid TestId = Guid.Parse("00000000-0000-7000-8000-000000000d02");
    public static readonly Guid PhysicsSectionId = Guid.Parse("00000000-0000-7000-8000-000000000d11");
    public static readonly Guid ChemistrySectionId = Guid.Parse("00000000-0000-7000-8000-000000000d12");
    public static readonly Guid MathsSectionId = Guid.Parse("00000000-0000-7000-8000-000000000d13");
    public static readonly Guid StudentId = Guid.Parse("00000000-0000-7000-8000-000000000e01");

    /// <summary>The moment every FakeClock starts at: 5 December 2026, 15:00 in India.</summary>
    public static DateTimeOffset Now { get; } = new FakeClock().UtcNow;

    /// <summary>Ten days from now, so a test that opens then is still in the future.</summary>
    public static DateTimeOffset Opens { get; } = new FakeClock().UtcNow.AddDays(10);

    // ---- Questions and drafts ----

    public static QuestionInfo Question(
        string subject = "Physics",
        string status = QuestionStatuses.Published,
        string family = ExamFamilies.Jee,
        string type = QuestionTypes.Single,
        Guid? id = null) => new()
        {
            Id = id ?? Guid.CreateVersion7(),
            Family = family,
            SubjectName = subject,
            TopicName = "Laws of Motion",
            Type = type,
            Status = status,
        };

    /// <summary>
    /// A JEE Main test of three sections with two questions each, all published, opening in ten days: ready to schedule.
    /// The sections carry made-up ids, as a builder sends for sections it has not saved yet.
    /// </summary>
    public static CompleteTest CompleteJeeMain()
    {
        var questions = new List<QuestionInfo>();
        var sections = new List<BuilderSectionDto>();

        foreach (var subject in new[] { "Physics", "Chemistry", "Mathematics" })
        {
            var ids = new List<Guid>();
            for (var count = 0; count < 2; count++)
            {
                var question = Question(subject);
                questions.Add(question);
                ids.Add(question.Id);
            }

            sections.Add(new BuilderSectionDto
            {
                Id = $"new-{subject}",
                Name = subject,
                Subject = subject,
                QuestionCount = 2,
                QuestionIds = ids,
            });
        }

        var draft = new TestDraftDto
        {
            Name = "JEE Main Full Test 1",
            SeriesId = SeriesId.ToString(),
            Exam = "jee-main",
            OpensAt = Opens,
            DurationMinutes = 180,
            Languages = ["en", "hi"],
            TimingMode = TimingModes.Overall,
            Sections = sections,
        };

        return new CompleteTest(draft, questions);
    }

    // ---- Saved tests ----

    public static TestRecord SavedTest(
        string status = TestStatuses.Draft,
        string? stored = null,
        int maxAttempts = 1,
        string accessMode = AccessModes.Series,
        string resultsPolicy = ResultsPolicies.Immediate,
        bool endAtWindowClose = false,
        string? review = null) => new()
        {
            Id = TestId,
            SeriesId = SeriesId,
            SeriesName = "JEE Main 2027 Test Series",
            ExamCode = "jee-main",
            Family = ExamFamilies.Jee,
            Name = "JEE Main Full Test 1",
            Kind = TestKinds.Full,
            DurationMinutes = 180,
            QuestionCount = 6,
            TotalMarks = 24,
            Status = status,
            StoredStatus = stored ?? status,
            OpensAt = Opens,
            ClosesAt = Opens.AddMinutes(180),
            EndAtWindowClose = endAtWindowClose,
            AccessMode = accessMode,
            Languages = ["en", "hi"],
            TimingMode = TimingModes.Overall,
            MaxAttempts = maxAttempts,
            ResultsPolicy = resultsPolicy,

            // Only an approved test can be past draft.
            ReviewStatus = review ?? (status == TestStatuses.Draft ? ReviewStatuses.Draft : ReviewStatuses.Approved),
        };

    public static IReadOnlyList<TestSectionRecord> SavedSections() =>
    [
        new TestSectionRecord { Id = PhysicsSectionId, Name = "Physics", SubjectName = "Physics", DisplayOrder = 1, QuestionCount = 2 },
        new TestSectionRecord { Id = ChemistrySectionId, Name = "Chemistry", SubjectName = "Chemistry", DisplayOrder = 2, QuestionCount = 2 },
        new TestSectionRecord { Id = MathsSectionId, Name = "Mathematics", SubjectName = "Mathematics", DisplayOrder = 3, QuestionCount = 2 },
    ];

    // ---- Series ----

    public static SeriesRecord Series(
        decimal price = 2999m,
        decimal mrp = 4999m,
        int testCount = 5,
        string status = SeriesStatuses.Draft,
        int validityMonths = 12) => new()
        {
            Id = SeriesId,
            Slug = "jee-main-2027-test-series",
            Name = "JEE Main 2027 Test Series",
            ExamCode = "jee-main",
            Tagline = "Full-length mocks in the real JEE Main pattern.",
            Status = status,
            Price = price,
            Mrp = mrp,
            ValidityMonths = validityMonths,
            FreeTestCount = 1,
            TestCount = testCount,
            Enrolled = 40,
            Languages = ["en", "hi"],
            FullCount = 3,
            ChapterCount = 2,
        };

    public static CouponRecord Coupon(
        string code = "SAVE10",
        string kind = CouponKinds.Percent,
        decimal value = 10m,
        Guid? seriesId = null,
        bool active = true,
        int used = 0,
        int? maxUses = null,
        DateTimeOffset? startsAt = null,
        DateTimeOffset? endsAt = null) => new()
        {
            Id = Guid.CreateVersion7(),
            SeriesId = seriesId,
            Code = code,
            Kind = kind,
            Value = value,
            Active = active,
            UsedCount = used,
            MaxUses = maxUses,
            StartsAt = startsAt ?? Now.AddDays(-1),
            EndsAt = endsAt,
        };

    // ---- Access ----

    public static TestAccessContext AccessContext(
        string status = TestStatuses.Live,
        DateTimeOffset? opensAt = null,
        DateTimeOffset? closesAt = null,
        string accessMode = AccessModes.Series,
        bool isFree = false,
        DateTimeOffset? subscriptionUntil = null,
        bool inBatch = false) => new()
        {
            TestId = TestId,
            SeriesId = SeriesId,
            AccessMode = accessMode,
            Status = status,
            OpensAt = opensAt ?? Now.AddHours(-1),
            ClosesAt = closesAt ?? Now.AddHours(2),
            DurationMinutes = 180,
            MaxAttempts = 2,
            IsFree = isFree,
            SubscriptionValidUntil = subscriptionUntil,
            InBatch = inBatch,
        };
}
