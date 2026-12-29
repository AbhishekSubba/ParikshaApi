using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Services;

public sealed class TestService : ITestService
{
    private readonly ITestRepository _tests;
    private readonly ISeriesRepository _series;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<TestDraftDto> _draftValidator;
    private readonly IValidator<TestListQuery> _queryValidator;
    private readonly IValidator<AddQuestionsToTestRequest> _addValidator;

    public TestService(
        ITestRepository tests,
        ISeriesRepository series,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<TestDraftDto> draftValidator,
        IValidator<TestListQuery> queryValidator,
        IValidator<AddQuestionsToTestRequest> addValidator)
    {
        _tests = tests;
        _series = series;
        _currentUser = currentUser;
        _clock = clock;
        _draftValidator = draftValidator;
        _queryValidator = queryValidator;
        _addValidator = addValidator;
    }

    // ------------------------------------------------------------------ Reading

    public async Task<Result<PagedResult<AdminTestRowDto>>> ListAsync(TestListQuery query, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        query ??= new TestListQuery();

        var invalid = await _queryValidator.CheckAsync(query, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? TestLimits.DefaultPageSize;
        var filter = new TestFilter(
            Filter(query.Status),
            Guid.TryParse(query.SeriesId, out var seriesId) ? seriesId : null,
            string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            (page - 1) * pageSize,
            pageSize);

        var found = await _tests.ListAsync(tenantId, filter, cancellationToken);

        return new PagedResult<AdminTestRowDto>(found.Items.Select(row => row.ToDto()).ToList(), found.Total, page, pageSize);
    }

    public async Task<Result<TestDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        return await LoadAsync(tenantId, id, cancellationToken);
    }

    // ------------------------------------------------------------------ Writing

    public Task<Result<TestDetailDto>> CreateAsync(SaveTestRequest request, CancellationToken cancellationToken) =>
        SaveAsync(null, request?.Test, schedule: false, cancellationToken);

    public Task<Result<TestDetailDto>> UpdateAsync(Guid id, SaveTestRequest request, CancellationToken cancellationToken) =>
        SaveAsync(id, request?.Test, schedule: false, cancellationToken);

    public Task<Result<TestDetailDto>> ScheduleAsync(Guid? id, ScheduleTestRequest request, CancellationToken cancellationToken) =>
        SaveAsync(id, request?.Test, schedule: true, cancellationToken);

    public async Task<Result<AddQuestionsToTestResult>> AddQuestionsAsync(Guid id, AddQuestionsToTestRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request ??= new AddQuestionsToTestRequest();
        request = request with { QuestionIds = request.QuestionIds ?? [] };

        var invalid = await _addValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var test = await _tests.GetAsync(tenantId, id, cancellationToken);
        if (test is null)
        {
            return Errors.TestNotFound;
        }

        if (TestStatuses.IsLocked(test.Status))
        {
            return Errors.TestLocked;
        }

        var sections = await _tests.GetSectionsAsync(tenantId, id, cancellationToken);
        var inTest = await _tests.GetQuestionsAsync(tenantId, id, cancellationToken);
        var found = (await _tests.GetQuestionInfoAsync(tenantId, request.QuestionIds, cancellationToken)).ToDictionary(question => question.Id);

        var taken = inTest.Select(question => question.Id).ToHashSet();
        var filled = sections.ToDictionary(section => section.Id, section => inTest.Count(question => question.SectionId == section.Id));

        var added = 0;
        var alreadyInTest = 0;
        var noMatchingSection = 0;
        var sectionFull = 0;
        var notPublished = 0;
        var sectionIds = new List<Guid>();
        var questionIds = new List<Guid>();

        foreach (var questionId in request.QuestionIds.Distinct())
        {
            if (!found.TryGetValue(questionId, out var question))
            {
                // Not a question of this institute. It is skipped without a word, like a question that was deleted meanwhile.
                continue;
            }

            if (taken.Contains(questionId))
            {
                alreadyInTest++;
                continue;
            }

            if (question.Status != QuestionStatuses.Published)
            {
                notPublished++;
                continue;
            }

            var matching = question.Family == test.Family
                ? sections.Where(section => ExamPatterns.SectionAccepts(section.SubjectName, question.SubjectName)).ToList()
                : [];

            if (matching.Count == 0)
            {
                noMatchingSection++;
                continue;
            }

            var open = matching.FirstOrDefault(section => filled[section.Id] < section.QuestionCount);
            if (open is null)
            {
                sectionFull++;
                continue;
            }

            filled[open.Id]++;
            taken.Add(questionId);
            sectionIds.Add(open.Id);
            questionIds.Add(questionId);
            added++;
        }

        if (added > 0)
        {
            var progress = sections
                .OrderBy(section => section.DisplayOrder)
                .Select(section => new SectionProgress(section.Name, section.QuestionCount, filled[section.Id], section.DurationMinutes))
                .ToList();
            var ready = TestReadiness.IsReady(
                new ReadinessInput(test.Name, test.SeriesId, test.OpensAt, test.DurationMinutes, test.Languages.Length, test.TimingMode, progress),
                _clock.UtcNow);

            // A scheduled test stays scheduled only while nothing is missing.
            var status = test.StoredStatus == TestStatuses.Scheduled && ready ? TestStatuses.Scheduled : TestStatuses.Draft;

            var saved = await _tests.AddQuestionsAsync(tenantId, userId, id, sectionIds, questionIds, status, cancellationToken);
            if (saved.IsFailure)
            {
                return saved.Error;
            }
        }

        return new AddQuestionsToTestResult
        {
            Added = added,
            AlreadyInTest = alreadyInTest,
            NoMatchingSection = noMatchingSection,
            SectionFull = sectionFull,
            NotPublished = notPublished,
        };
    }

    // ------------------------------------------------------------------ Saving a test

    private async Task<Result<TestDetailDto>> SaveAsync(Guid? id, TestDraftDto? input, bool schedule, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        var draft = input.Normalized();

        var invalid = await _draftValidator.CheckAsync(draft, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var pattern = ExamPatterns.Find(draft.Exam)!;

        TestRecord? existing = null;
        var existingSectionIds = new HashSet<Guid>();
        IReadOnlyList<Guid> existingBatchIds = [];
        if (id is { } existingId)
        {
            existing = await _tests.GetAsync(tenantId, existingId, cancellationToken);
            if (existing is null)
            {
                return Errors.TestNotFound;
            }

            if (TestStatuses.IsLocked(existing.Status))
            {
                return Errors.TestLocked;
            }

            existingSectionIds = (await _tests.GetSectionsAsync(tenantId, existingId, cancellationToken)).Select(section => section.Id).ToHashSet();
            existingBatchIds = await _tests.GetBatchIdsAsync(tenantId, existingId, cancellationToken);
        }

        // The series must be one of this institute's.
        Guid? seriesId = null;
        if (draft.SeriesId.Length > 0)
        {
            if (!Guid.TryParse(draft.SeriesId, out var parsed) || await _series.GetAsync(tenantId, parsed, cancellationToken) is null)
            {
                return Errors.ValidationField("seriesId", "We could not find this series. Choose another one.");
            }

            seriesId = parsed;
        }

        // Every question must be one of this institute's, from this exam's group, and in a section that takes its subject.
        var requestedIds = draft.Sections.SelectMany(section => section.QuestionIds).ToList();
        var found = new Dictionary<Guid, QuestionInfo>();
        if (requestedIds.Count > 0)
        {
            foreach (var question in await _tests.GetQuestionInfoAsync(tenantId, requestedIds, cancellationToken))
            {
                found[question.Id] = question;
            }
        }

        var problems = QuestionProblems(draft, pattern, found);
        if (problems.Count > 0)
        {
            return Errors.Validation(problems);
        }

        var now = _clock.UtcNow;
        var progress = draft.Sections
            .Select(section => new SectionProgress(section.Name, section.QuestionCount, section.QuestionIds.Count, section.DurationMinutes))
            .ToList();
        var blockers = TestReadiness
            .Blockers(new ReadinessInput(draft.Name, seriesId, draft.OpensAt, draft.DurationMinutes, draft.Languages.Count, draft.TimingMode, progress), now)
            .ToList();

        var accessMode = draft.AccessMode ?? existing?.AccessMode ?? AccessModes.Series;
        var batchIds = accessMode == AccessModes.Batches
            ? (draft.BatchIds ?? existingBatchIds).Distinct().ToList()
            : [];

        if (schedule)
        {
            var unpublished = requestedIds.Count(questionId => found[questionId].Status != QuestionStatuses.Published);
            if (unpublished > 0)
            {
                blockers.Add(unpublished == 1
                    ? "1 question in this test is not published. Publish it or remove it from the test."
                    : $"{unpublished} questions in this test are not published. Publish them or remove them from the test.");
            }

            if (accessMode == AccessModes.Batches && batchIds.Count == 0)
            {
                blockers.Add("Choose at least one batch, or open the test to the whole series.");
            }

            if (blockers.Count > 0)
            {
                return Errors.TestNotReady(blockers);
            }
        }

        // A scheduled test stays scheduled while it is complete, and goes back to draft when a change leaves it short.
        var status = schedule || (existing?.StoredStatus == TestStatuses.Scheduled && blockers.Count == 0)
            ? TestStatuses.Scheduled
            : TestStatuses.Draft;

        var questionCount = draft.Sections.Sum(section => section.QuestionCount);
        var kind = draft.Kind
            ?? TestKindClassifier.Classify(pattern, draft.Sections.Select(section => new SectionShape(section.Name, section.QuestionCount)).ToList());

        var usedSectionIds = new HashSet<Guid>();
        var sections = draft.Sections
            .Select((section, index) => new SectionWrite(
                SectionIdFor(section, existingSectionIds, usedSectionIds),
                section.Name,
                section.Subject,
                index + 1,
                section.QuestionCount,
                section.DurationMinutes,
                null,
                RulesFor(pattern, section, found),
                section.QuestionIds))
            .ToList();

        var write = new TestWrite(
            id ?? Guid.CreateVersion7(),
            id is null,
            seriesId,
            pattern.Code,
            draft.Name,
            kind,
            draft.DurationMinutes,
            questionCount,
            pattern.MarksForQuestions(questionCount),
            status,
            draft.OpensAt,
            TestWindow.ClosesAt(draft.OpensAt, draft.DurationMinutes, draft.ClosesAt),
            draft.EndAtWindowClose ?? existing?.EndAtWindowClose ?? false,
            accessMode,
            draft.Languages,
            draft.TimingMode,
            draft.Rules.ShuffleQuestions,
            draft.Rules.ShuffleOptions,
            draft.Rules.WarnOnTabSwitch,
            draft.Rules.TabSwitchLimit,
            draft.Rules.ShowAnswersAfterTest,
            draft.Rules.AllowPause,
            draft.MaxAttempts ?? existing?.MaxAttempts ?? 1,
            draft.ResultsPolicy ?? existing?.ResultsPolicy ?? ResultsPolicies.Immediate,
            sections,
            batchIds);

        var saved = await _tests.SaveAsync(tenantId, userId, write, cancellationToken);
        if (saved.IsFailure)
        {
            return saved.Error;
        }

        return await LoadAsync(tenantId, write.Id, cancellationToken);
    }

    private async Task<Result<TestDetailDto>> LoadAsync(Guid tenantId, Guid id, CancellationToken cancellationToken)
    {
        var test = await _tests.GetAsync(tenantId, id, cancellationToken);
        if (test is null)
        {
            return Errors.TestNotFound;
        }

        var sections = await _tests.GetSectionsAsync(tenantId, id, cancellationToken);
        var questions = await _tests.GetQuestionsAsync(tenantId, id, cancellationToken);
        var batchIds = await _tests.GetBatchIdsAsync(tenantId, id, cancellationToken);

        return test.ToDto(sections, questions, batchIds);
    }

    /// <summary>
    /// A section keeps the id it had when the test is saved again. A new section, or one that sent some other text as its
    /// id, gets a new one.
    /// </summary>
    private static Guid SectionIdFor(BuilderSectionDto section, HashSet<Guid> existing, HashSet<Guid> used)
    {
        var id = Guid.TryParse(section.Id, out var given) && existing.Contains(given) && !used.Contains(given)
            ? given
            : Guid.CreateVersion7();

        used.Add(id);
        return id;
    }

    /// <summary>
    /// One rule for each type of question the exam uses, and one for each other type found in the section, so every
    /// question has a marking whatever its type.
    /// </summary>
    private static List<SectionRuleWrite> RulesFor(ExamPattern pattern, BuilderSectionDto section, Dictionary<Guid, QuestionInfo> found)
    {
        var types = pattern.Marking.Keys
            .Concat(section.QuestionIds.Where(found.ContainsKey).Select(questionId => found[questionId].Type))
            .Distinct(StringComparer.Ordinal);

        return types
            .Select(type =>
            {
                var marking = pattern.MarkingFor(type);
                return new SectionRuleWrite(type, marking.Correct, marking.Lost, 0, false, null);
            })
            .ToList();
    }

    private static Dictionary<string, string[]> QuestionProblems(TestDraftDto draft, ExamPattern pattern, Dictionary<Guid, QuestionInfo> found)
    {
        var problems = new Dictionary<string, string[]>();

        for (var index = 0; index < draft.Sections.Count; index++)
        {
            var section = draft.Sections[index];
            var messages = new List<string>();

            var missing = section.QuestionIds.Count(questionId => !found.ContainsKey(questionId));
            if (missing > 0)
            {
                messages.Add(missing == 1 ? "1 question was not found. It may have been removed." : $"{missing} questions were not found. They may have been removed.");
            }

            var known = section.QuestionIds.Where(found.ContainsKey).Select(questionId => found[questionId]).ToList();

            var otherExam = known.Count(question => question.Family != pattern.Family);
            if (otherExam > 0)
            {
                messages.Add(otherExam == 1 ? "1 question belongs to a different exam group." : $"{otherExam} questions belong to a different exam group.");
            }

            var otherSubject = known.Count(question => question.Family == pattern.Family && !ExamPatterns.SectionAccepts(section.Subject, question.SubjectName));
            if (otherSubject > 0)
            {
                messages.Add(otherSubject == 1
                    ? $"1 question is not in the subject {section.Subject}."
                    : $"{otherSubject} questions are not in the subject {section.Subject}.");
            }

            if (messages.Count > 0)
            {
                problems[$"sections[{index}].questionIds"] = messages.ToArray();
            }
        }

        return problems;
    }

    private static string? Filter(string? value) =>
        string.IsNullOrWhiteSpace(value) || value == "all" ? null : value.Trim();
}
