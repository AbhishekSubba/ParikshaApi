using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

/// <summary>How a test behaves for the student. The same shape as the React app's TestRules.</summary>
public sealed record TestRulesDto
{
    public bool ShuffleQuestions { get; init; } = true;
    public bool ShuffleOptions { get; init; } = true;

    /// <summary>Warn the student when they leave the test page.</summary>
    public bool WarnOnTabSwitch { get; init; } = true;

    /// <summary>After this many warnings the test submits itself. 0 means never.</summary>
    public int TabSwitchLimit { get; init; } = 3;

    public bool ShowAnswersAfterTest { get; init; } = true;
    public bool AllowPause { get; init; }
}

/// <summary>A section of a test in the builder. The same shape as the React app's BuilderSection.</summary>
public sealed record BuilderSectionDto
{
    /// <summary>A new section may carry any text here. The server gives every saved section its own id.</summary>
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    /// <summary>The question bank subject the questions come from, or "General Studies" for any.</summary>
    public string Subject { get; init; } = string.Empty;

    /// <summary>How many questions the section needs.</summary>
    public int QuestionCount { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DurationMinutes { get; init; }

    /// <summary>
    /// How each type of question is marked in this section. Leave it out and the section keeps the marking it was saved with, or
    /// takes the exam pattern's when it is new. The marks have to be the exam pattern's or those of a paper of an earlier year.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SectionMarkingDto>? Marking { get; init; }

    /// <summary>
    /// For "answer any 5 of 10", as in some earlier papers: only the first 5 answers count. It goes with the marking: when both are left
    /// out, a section keeps the limit it was saved with. The number has to be one a paper of that exam had.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxAttemptQuestions { get; init; }

    public IReadOnlyList<Guid> QuestionIds { get; init; } = [];
}

/// <summary>The marks for one type of question in a section. Wrong is zero or negative.</summary>
public sealed record SectionMarkingDto
{
    /// <summary>single, multiple, numerical or passage. A passage question is marked like a single one unless it has its own line.</summary>
    public string Type { get; init; } = string.Empty;

    public decimal Correct { get; init; }
    public decimal Wrong { get; init; }

    /// <summary>Marks for each right option when only some of them are chosen. Only for multiple.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public decimal? PartialPerOption { get; init; }
}

/// <summary>
/// A test as the builder edits it. The same shape as the React app's TestDraft. The fields under "Optional" are not in
/// the React app yet: leave them out and each takes its default.
/// </summary>
public sealed record TestDraftDto
{
    public string Name { get; init; } = string.Empty;

    /// <summary>The series, or an empty string while none is chosen.</summary>
    public string SeriesId { get; init; } = string.Empty;

    /// <summary>jee-main, jee-advanced, neet-ug, upsc-prelims, ssc-cgl, ssc-chsl, bank-po, bank-clerk or rrb-ntpc.</summary>
    public string Exam { get; init; } = string.Empty;

    public DateTimeOffset? OpensAt { get; init; }
    public int DurationMinutes { get; init; }

    /// <summary>en and hi.</summary>
    public IReadOnlyList<string> Languages { get; init; } = [];

    /// <summary>overall or sectional.</summary>
    public string TimingMode { get; init; } = "overall";

    public IReadOnlyList<BuilderSectionDto> Sections { get; init; } = [];
    public TestRulesDto Rules { get; init; } = new();

    // Optional.

    /// <summary>full, chapter or sectional. Worked out from the sections when it is left out.</summary>
    public string? Kind { get; init; }

    /// <summary>The last moment a student may start. By default the test stays open.</summary>
    public DateTimeOffset? ClosesAt { get; init; }

    /// <summary>When true an attempt ends when the window closes, even if its own time is not up.</summary>
    public bool? EndAtWindowClose { get; init; }

    /// <summary>free, series or batches. Default series.</summary>
    public string? AccessMode { get; init; }

    /// <summary>How many times a student may take the test. Default 1.</summary>
    public int? MaxAttempts { get; init; }

    /// <summary>immediate, after_window or manual. Default immediate.</summary>
    public string? ResultsPolicy { get; init; }

    /// <summary>The batches a "batches" test is open to.</summary>
    public IReadOnlyList<Guid>? BatchIds { get; init; }

    /// <summary>The year of the earlier exam the test is made from. 0 for none. Left out: the year and the paper stay as they are.</summary>
    public int? ExamYear { get; init; }

    /// <summary>Its paper number, when that exam had several. Only read together with ExamYear.</summary>
    public int? PaperNo { get; init; }
}

public sealed record SaveTestRequest
{
    public TestDraftDto Test { get; init; } = new();
}

/// <summary>GET /admin/tests/my-subjects. What the signed-in person may make tests of.</summary>
public sealed record MyTestSubjectsDto
{
    /// <summary>True for an Admin and the SuperAdmin. Subjects is empty then.</summary>
    public bool All { get; init; }

    /// <summary>A teacher's own subjects. Empty until an Admin chooses them.</summary>
    public IReadOnlyList<TeacherSubjectDto> Subjects { get; init; } = [];
}

/// <summary>POST /admin/tests/{id}/request-changes. What has to change before the test can be approved.</summary>
public sealed record RequestChangesRequest
{
    public string Note { get; init; } = string.Empty;
}

/// <summary>
/// POST /admin/tests/{id}/publish. Times only: the test goes live exactly as it was approved.
/// </summary>
public sealed record PublishTestRequest
{
    /// <summary>When it opens. Leave it out to open it now.</summary>
    public DateTimeOffset? OpensAt { get; init; }

    /// <summary>The last moment a student may start. Leave it out to keep the test open.</summary>
    public DateTimeOffset? ClosesAt { get; init; }
}

/// <summary>A test with its sections and questions, for the builder. The same shape as the React app's TestDetail.</summary>
public sealed record TestDetailDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string SeriesId { get; init; } = string.Empty;
    public string Exam { get; init; } = string.Empty;
    public DateTimeOffset? OpensAt { get; init; }
    public int DurationMinutes { get; init; }
    public IReadOnlyList<string> Languages { get; init; } = [];
    public string TimingMode { get; init; } = string.Empty;
    public IReadOnlyList<BuilderSectionDto> Sections { get; init; } = [];
    public TestRulesDto Rules { get; init; } = new();

    /// <summary>draft, scheduled, live or ended.</summary>
    public string Status { get; init; } = string.Empty;

    public int Registered { get; init; }

    /// <summary>Marks for the whole test: every question at the marks of its section.</summary>
    public decimal TotalMarks { get; init; }

    /// <summary>The questions in the sections, so the builder can show them without more calls.</summary>
    public IReadOnlyList<QuestionListItemDto> Questions { get; init; } = [];

    /// <summary>The marks for one question of each type in the exam pattern. A section's own marks are in its marking.</summary>
    public IReadOnlyDictionary<string, MarkingSchemeDto> Marking { get; init; } = new Dictionary<string, MarkingSchemeDto>();

    public string Kind { get; init; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? ClosesAt { get; init; }

    public bool EndAtWindowClose { get; init; }
    public string AccessMode { get; init; } = string.Empty;
    public int MaxAttempts { get; init; }
    public string ResultsPolicy { get; init; } = string.Empty;
    public IReadOnlyList<Guid> BatchIds { get; init; } = [];

    /// <summary>draft, submitted, changes-requested or approved.</summary>
    public string ReviewStatus { get; init; } = string.Empty;

    /// <summary>What the Admin asked to change, when the status is changes-requested.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ReviewNote { get; init; }

    /// <summary>Who approved it or sent it back. Empty when nobody has.</summary>
    public string ReviewedBy { get; init; } = string.Empty;

    /// <summary>When it was last sent for checking. Approving sends it back, so that nobody approves a version they have not read.</summary>
    public DateTimeOffset? SubmittedAt { get; init; }

    /// <summary>Whether the signed-in person may work on this test. False for a teacher of another subject.</summary>
    public bool CanEdit { get; init; }

    /// <summary>The year and paper of the earlier exam it was made from, if it was.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ExamYear { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PaperNo { get; init; }
}

/// <summary>One row of the tests table. The same shape as the React app's AdminTestRow.</summary>
public sealed record AdminTestRowDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string SeriesId { get; init; } = string.Empty;
    public string SeriesName { get; init; } = string.Empty;
    public string Exam { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;

    /// <summary>Null while a draft has no date yet.</summary>
    public DateTimeOffset? OpensAt { get; init; }

    public int DurationMinutes { get; init; }

    /// <summary>How many questions the pattern asks for.</summary>
    public int TotalQuestions { get; init; }

    /// <summary>How many are in the test now.</summary>
    public int AddedQuestions { get; init; }

    public int Registered { get; init; }
    public string UpdatedBy { get; init; } = string.Empty;

    /// <summary>draft, submitted, changes-requested or approved.</summary>
    public string ReviewStatus { get; init; } = string.Empty;

    /// <summary>The year and paper of the earlier exam it was made from, if it was.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ExamYear { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PaperNo { get; init; }
}

/// <summary>GET /admin/tests. The query string of the React app's TestListQuery.</summary>
public sealed class TestListQuery
{
    /// <summary>draft, to-check, approved, scheduled, live or ended. Empty or "all" for every status.</summary>
    public string? Status { get; set; }

    public string? SeriesId { get; set; }

    /// <summary>Only tests made from the papers of this year.</summary>
    public int? ExamYear { get; set; }

    public string? Search { get; set; }
    public int? Page { get; set; }
    public int? PageSize { get; set; }
}

public sealed record AddQuestionsToTestRequest
{
    public IReadOnlyList<Guid> QuestionIds { get; init; } = [];
}

/// <summary>What happened to the questions that were sent. Every question is counted once.</summary>
public sealed record AddQuestionsToTestResult
{
    public int Added { get; init; }

    /// <summary>Not added because the test already has them.</summary>
    public int AlreadyInTest { get; init; }

    /// <summary>Not added because no section of the test takes that subject.</summary>
    public int NoMatchingSection { get; init; }

    /// <summary>Not added because the section that takes them already has every question it needs.</summary>
    public int SectionFull { get; init; }

    /// <summary>Not added because only published questions can go into a test.</summary>
    public int NotPublished { get; init; }
}

/// <summary>Whether the signed-in student may start a test now, and how they get in.</summary>
public sealed record TestAccessDto
{
    public Guid TestId { get; init; }
    public bool CanStart { get; init; }

    /// <summary>ok, not_found, not_open_yet, closed or not_entitled.</summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>free, subscription or batch. Set when the student may start.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Entitlement { get; init; }

    public DateTimeOffset? OpensAt { get; init; }
    public DateTimeOffset? ClosesAt { get; init; }
    public int DurationMinutes { get; init; }
    public int MaxAttempts { get; init; }

    /// <summary>The series to buy when the reason is not_entitled.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? SeriesId { get; init; }
}

/// <summary>POST /admin/tests/{id}/approve</summary>
public sealed record ApproveTestRequest
{
    /// <summary>submittedAt of the test as the Admin has it on the screen. 409 TEST_CHANGED when it was sent again since.</summary>
    public DateTimeOffset? SubmittedAt { get; init; }
}
