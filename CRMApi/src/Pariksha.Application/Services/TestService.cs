using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Content;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Services;

public sealed class TestService : ITestService
{
    private readonly ITestRepository _tests;
    private readonly ISeriesRepository _series;
    private readonly ITeacherSubjectRepository _teacherSubjects;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<TestDraftDto> _draftValidator;
    private readonly IValidator<TestListQuery> _queryValidator;
    private readonly IValidator<AddQuestionsToTestRequest> _addValidator;
    private readonly IValidator<RequestChangesRequest> _changesValidator;

    public TestService(
        ITestRepository tests,
        ISeriesRepository series,
        ITeacherSubjectRepository teacherSubjects,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<TestDraftDto> draftValidator,
        IValidator<TestListQuery> queryValidator,
        IValidator<AddQuestionsToTestRequest> addValidator,
        IValidator<RequestChangesRequest> changesValidator)
    {
        _tests = tests;
        _series = series;
        _teacherSubjects = teacherSubjects;
        _currentUser = currentUser;
        _clock = clock;
        _draftValidator = draftValidator;
        _queryValidator = queryValidator;
        _addValidator = addValidator;
        _changesValidator = changesValidator;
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
            pageSize,
            query.ExamYear);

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

    public async Task<Result<MyTestSubjectsDto>> GetMySubjectsAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var own = await OwnSubjectsAsync(tenantId, cancellationToken);
        return new MyTestSubjectsDto { All = own is null, Subjects = own?.Select(subject => subject.ToDto()).ToList() ?? [] };
    }

    // ------------------------------------------------------------------ Writing

    public Task<Result<TestDetailDto>> CreateAsync(SaveTestRequest request, CancellationToken cancellationToken) =>
        SaveAsync(null, request?.Test, cancellationToken);

    public Task<Result<TestDetailDto>> UpdateAsync(Guid id, SaveTestRequest request, CancellationToken cancellationToken) =>
        SaveAsync(id, request?.Test, cancellationToken);

    // ------------------------------------------------------------------ From draft to live

    public async Task<Result<TestDetailDto>> SubmitAsync(Guid id, CancellationToken cancellationToken)
    {
        var opened = await OpenForStepAsync(id, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        var (tenantId, userId, test, sections, questions) = opened.Value;
        if (await MissingAsync(tenantId, test, sections, questions, cancellationToken) is { } missing)
        {
            return missing;
        }

        return await StepAsync(tenantId, id, _tests.ReviewAsync(tenantId, userId, id, ReviewActions.Submit, null, _clock.UtcNow, null, cancellationToken), cancellationToken);
    }

    public async Task<Result<TestDetailDto>> ApproveAsync(Guid id, ApproveTestRequest request, CancellationToken cancellationToken)
    {
        if (!Roles.IsAdmin(_currentUser.Role))
        {
            return Errors.Forbidden;
        }

        // Without the version the Admin has read, nobody knows what is being approved.
        if (request?.SubmittedAt is not { } submittedAt)
        {
            return Errors.TestChanged;
        }

        var opened = await OpenForStepAsync(id, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        // A question can be archived after the test was sent, so it is looked at again.
        var (tenantId, userId, test, sections, questions) = opened.Value;
        if (await MissingAsync(tenantId, test, sections, questions, cancellationToken) is { } missing)
        {
            return missing;
        }

        return await StepAsync(tenantId, id, _tests.ReviewAsync(tenantId, userId, id, ReviewActions.Approve, null, _clock.UtcNow, submittedAt, cancellationToken), cancellationToken);
    }

    public async Task<Result<TestDetailDto>> RequestChangesAsync(Guid id, RequestChangesRequest request, CancellationToken cancellationToken)
    {
        if (!Roles.IsAdmin(_currentUser.Role))
        {
            return Errors.Forbidden;
        }

        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request ??= new RequestChangesRequest();
        if (await _changesValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        return await StepAsync(
            tenantId, id, _tests.ReviewAsync(tenantId, userId, id, ReviewActions.RequestChanges, request.Note.Trim(), _clock.UtcNow, null, cancellationToken), cancellationToken);
    }

    public async Task<Result<TestDetailDto>> PublishAsync(Guid id, PublishTestRequest request, CancellationToken cancellationToken)
    {
        request ??= new PublishTestRequest();

        var opened = await OpenForStepAsync(id, cancellationToken);
        if (opened.IsFailure)
        {
            return opened.Error;
        }

        var (tenantId, userId, test, sections, questions) = opened.Value;
        if (test.ReviewStatus != ReviewStatuses.Approved)
        {
            return Errors.TestNotApproved;
        }

        if (await MissingAsync(tenantId, test, sections, questions, cancellationToken) is { } missing)
        {
            return missing;
        }

        var now = _clock.UtcNow;
        var opensAt = request.OpensAt is { } wanted && wanted > now ? wanted : now;
        if (request.ClosesAt is { } closesAt && closesAt < opensAt.AddMinutes(test.DurationMinutes))
        {
            return Errors.ValidationField("closesAt", "Leave enough time for one whole attempt before the test closes.");
        }

        if (request.ClosesAt is null && test.ResultsPolicy == ResultsPolicies.AfterWindow)
        {
            return Errors.ValidationField("closesAt", "Results of this test come out when it closes, so choose a closing time.");
        }

        return await StepAsync(tenantId, id, _tests.PublishAsync(tenantId, userId, id, opensAt, request.ClosesAt, now, cancellationToken), cancellationToken);
    }

    public async Task<Result<TestDetailDto>> CloseAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        var test = await _tests.GetAsync(tenantId, id, cancellationToken);
        if (test is null)
        {
            return Errors.TestNotFound;
        }

        var sections = await _tests.GetSectionsAsync(tenantId, id, cancellationToken);
        if (RefusalFor(await OwnSubjectsAsync(tenantId, cancellationToken), test.Family, sections.Select(section => section.SubjectName)) is { } refusal)
        {
            return refusal;
        }

        return await StepAsync(tenantId, id, _tests.CloseAsync(tenantId, userId, id, _clock.UtcNow, cancellationToken), cancellationToken);
    }

    private sealed record OpenedTest(
        Guid TenantId, Guid UserId, TestRecord Test, IReadOnlyList<TestSectionRecord> Sections, IReadOnlyList<TestQuestionRecord> Questions);

    /// <summary>Loads a test that students cannot see yet, for someone who may work on it.</summary>
    private async Task<Result<OpenedTest>> OpenForStepAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        var test = await _tests.GetAsync(tenantId, id, cancellationToken);
        if (test is null)
        {
            return Errors.TestNotFound;
        }

        var sections = await _tests.GetSectionsAsync(tenantId, id, cancellationToken);
        if (RefusalFor(await OwnSubjectsAsync(tenantId, cancellationToken), test.Family, sections.Select(section => section.SubjectName)) is { } refusal)
        {
            return refusal;
        }

        if (TestStatuses.IsLocked(test.Status))
        {
            return Errors.TestLocked;
        }

        return new OpenedTest(tenantId, userId, test, sections, await _tests.GetQuestionsAsync(tenantId, id, cancellationToken));
    }

    private async Task<Result<TestDetailDto>> StepAsync(Guid tenantId, Guid id, Task<Result> step, CancellationToken cancellationToken)
    {
        var done = await step;
        return done.IsSuccess ? await LoadAsync(tenantId, id, cancellationToken) : done.Error;
    }

    /// <summary>TEST_NOT_READY with everything a saved test still lacks, or null when it is complete.</summary>
    private async Task<Error?> MissingAsync(
        Guid tenantId, TestRecord test, IReadOnlyList<TestSectionRecord> sections, IReadOnlyList<TestQuestionRecord> questions, CancellationToken cancellationToken)
    {
        var progress = sections
            .OrderBy(section => section.DisplayOrder)
            .Select(section => new SectionProgress(
                section.Name, section.QuestionCount, questions.Count(question => question.SectionId == section.Id), section.DurationMinutes))
            .ToList();
        var blockers = TestReadiness
            .Blockers(new ReadinessInput(test.Name, test.SeriesId, test.DurationMinutes, test.Languages.Length, test.TimingMode, progress))
            .ToList();

        if (sections.Count == 0)
        {
            blockers.Add("Add a section with questions.");
        }

        AddUnpublished(blockers, questions.Count(question => question.Status != QuestionStatuses.Published));

        if (test.AccessMode == AccessModes.Batches && (await _tests.GetBatchIdsAsync(tenantId, test.Id, cancellationToken)).Count == 0)
        {
            blockers.Add("Choose at least one batch, or open the test to the whole series.");
        }

        return blockers.Count > 0 ? Errors.TestNotReady(blockers) : null;
    }

    private static void AddUnpublished(List<string> blockers, int unpublished)
    {
        if (unpublished > 0)
        {
            blockers.Add(unpublished == 1
                ? "1 question in this test is not published. Publish it or remove it from the test."
                : $"{unpublished} questions in this test are not published. Publish them or remove them from the test.");
        }
    }

    // ------------------------------------------------------------------ A teacher's own subjects

    /// <summary>The subjects a teacher was given, or null for an Admin or the SuperAdmin, who may work on every test.</summary>
    private async Task<IReadOnlyList<TeacherSubjectRecord>?> OwnSubjectsAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        if (Roles.IsAdmin(_currentUser.Role))
        {
            return null;
        }

        return _currentUser.UserId is { } userId ? await _teacherSubjects.ListAsync(tenantId, userId, cancellationToken) : [];
    }

    /// <summary>
    /// A teacher works on tests in which every section takes one of their own subjects. Null means that they may. A teacher whose subjects
    /// were never chosen may not work on any test yet: "every subject" has to be somebody's decision.
    /// </summary>
    private static Error? RefusalFor(IReadOnlyList<TeacherSubjectRecord>? own, string family, IEnumerable<string> sectionSubjects)
    {
        if (own is null)
        {
            return null;
        }

        if (own.Count == 0)
        {
            return Errors.NoSubjectsYet;
        }

        var inFamily = own.Where(subject => subject.Family == family).ToList();
        return inFamily.Count > 0 && sectionSubjects.All(section => inFamily.Any(subject => ExamPatterns.SectionAccepts(section, subject.Name)))
            ? null
            : Errors.TestNotYourSubject;
    }

    /// <summary>A General Studies section takes any subject, so the questions themselves are looked at too.</summary>
    private static bool AllOwnQuestions(IReadOnlyList<TeacherSubjectRecord>? own, IEnumerable<QuestionInfo> questions) =>
        own is null || questions.All(question => own.Any(subject =>
            subject.Family == question.Family && string.Equals(subject.Name, question.SubjectName, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Where a test stands after someone changed it. An Admin's change keeps it where it was, because an Admin is who checks. A teacher's
    /// change to a test that was sent or approved starts the checking again. A note about changes stays until the test is sent again.
    /// </summary>
    private string ReviewAfterChange(string? current) =>
        current is null ? ReviewStatuses.Draft
        : Roles.IsAdmin(_currentUser.Role) || current == ReviewStatuses.ChangesRequested ? current
        : ReviewStatuses.Draft;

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
        var own = await OwnSubjectsAsync(tenantId, cancellationToken);
        if (RefusalFor(own, test.Family, sections.Select(section => section.SubjectName)) is { } refusal)
        {
            return refusal;
        }

        var inTest = await _tests.GetQuestionsAsync(tenantId, id, cancellationToken);
        var found = (await _tests.GetQuestionInfoAsync(tenantId, request.QuestionIds, cancellationToken)).ToDictionary(question => question.Id);
        if (!AllOwnQuestions(own, found.Values))
        {
            return Errors.TestNotYourSubject;
        }

        var taken = inTest.Select(question => question.Id).ToHashSet();
        var filled = sections.ToDictionary(section => section.Id, section => inTest.Count(question => question.SectionId == section.Id));
        var typesOf = (await _tests.GetSectionRulesAsync(tenantId, id, cancellationToken)).ToLookup(rule => rule.SectionId, rule => rule.QuestionType);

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

            // A paper of an earlier year has several sections for one subject, each for one type of question.
            if (matching.Count > 1)
            {
                matching = matching.Where(section => !typesOf[section.Id].Any() || typesOf[section.Id].Contains(question.Type)).ToList();
            }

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
                new ReadinessInput(test.Name, test.SeriesId, test.DurationMinutes, test.Languages.Length, test.TimingMode, progress));

            // A scheduled test stays scheduled only while nothing is missing and it is still approved.
            var review = ReviewAfterChange(test.ReviewStatus);
            var status = test.StoredStatus == TestStatuses.Scheduled && ready && review == ReviewStatuses.Approved
                ? TestStatuses.Scheduled
                : TestStatuses.Draft;

            var saved = await _tests.AddQuestionsAsync(tenantId, userId, id, sectionIds, questionIds, status, Roles.IsAdmin(_currentUser.Role) ? null : review, cancellationToken);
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

    private async Task<Result<TestDetailDto>> SaveAsync(Guid? id, TestDraftDto? input, CancellationToken cancellationToken)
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

        var own = await OwnSubjectsAsync(tenantId, cancellationToken);
        if (RefusalFor(own, pattern.Family, draft.Sections.Select(section => section.Subject)) is { } refusal)
        {
            return refusal;
        }

        TestRecord? existing = null;
        var existingSectionIds = new HashSet<Guid>();
        IReadOnlyList<Guid> existingBatchIds = [];
        var savedLimits = new Dictionary<Guid, int>();
        ILookup<Guid, SectionRule> savedRules = Array.Empty<SectionRuleRecord>().ToLookup(rule => rule.SectionId, rule => rule.ToRule());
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

            var existingSections = await _tests.GetSectionsAsync(tenantId, existingId, cancellationToken);
            if (RefusalFor(own, existing.Family, existingSections.Select(section => section.SubjectName)) is { } notYours)
            {
                return notYours;
            }

            existingSectionIds = existingSections.Select(section => section.Id).ToHashSet();
            existingBatchIds = await _tests.GetBatchIdsAsync(tenantId, existingId, cancellationToken);

            // The marks of another exam mean nothing for this one.
            if (existing.ExamCode == pattern.Code)
            {
                savedRules = (await _tests.GetSectionRulesAsync(tenantId, existingId, cancellationToken)).ToLookup(rule => rule.SectionId, rule => rule.ToRule());
                savedLimits = existingSections.Where(section => section.MaxAttemptQuestions.HasValue).ToDictionary(section => section.Id, section => section.MaxAttemptQuestions!.Value);
            }
        }

        var unknownMarks = MarkingProblems(draft, pattern, savedRules, savedLimits.Values);
        if (unknownMarks.Count > 0)
        {
            return Errors.Validation(unknownMarks);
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

        if (!AllOwnQuestions(own, found.Values))
        {
            return Errors.TestNotYourSubject;
        }

        var progress = draft.Sections
            .Select(section => new SectionProgress(section.Name, section.QuestionCount, section.QuestionIds.Count, section.DurationMinutes))
            .ToList();
        var blockers = TestReadiness
            .Blockers(new ReadinessInput(draft.Name, seriesId, draft.DurationMinutes, draft.Languages.Count, draft.TimingMode, progress))
            .ToList();

        var accessMode = draft.AccessMode ?? existing?.AccessMode ?? AccessModes.Series;
        var batchIds = accessMode == AccessModes.Batches
            ? (draft.BatchIds ?? existingBatchIds).Distinct().ToList()
            : [];

        AddUnpublished(blockers, requestedIds.Count(questionId => found[questionId].Status != QuestionStatuses.Published));
        if (accessMode == AccessModes.Batches && batchIds.Count == 0)
        {
            blockers.Add("Choose at least one batch, or open the test to the whole series.");
        }

        // A scheduled test stays scheduled while it is complete and approved, and goes back to draft otherwise.
        var review = ReviewAfterChange(existing?.ReviewStatus);
        var staysScheduled = existing?.StoredStatus == TestStatuses.Scheduled
            && blockers.Count == 0
            && review == ReviewStatuses.Approved
            && draft.OpensAt > _clock.UtcNow;
        var status = staysScheduled
            ? TestStatuses.Scheduled
            : TestStatuses.Draft;

        var questionCount = draft.Sections.Sum(section => section.QuestionCount);
        var kind = draft.Kind
            ?? TestKindClassifier.Classify(pattern, draft.Sections.Select(section => new SectionShape(section.Name, section.QuestionCount, section.Subject)).ToList());

        var usedSectionIds = new HashSet<Guid>();
        var sections = new List<SectionWrite>();
        var totalMarks = 0m;
        foreach (var section in draft.Sections)
        {
            var sectionId = SectionIdFor(section, existingSectionIds, usedSectionIds);
            var types = section.QuestionIds.Select(questionId => found[questionId].Type).ToList();
            var rules = SectionMarking.Rules(pattern, section.Marking?.Select(line => line.ToRule()).ToList(), savedRules[sectionId].ToList(), types);

            // Like the marking, the limit stays when the request says nothing about either. It ends when the section shrinks to it.
            var limit = section.MaxAttemptQuestions
                ?? (section.Marking is null && savedLimits.TryGetValue(sectionId, out var savedLimit) && savedLimit < section.QuestionCount ? savedLimit : null);

            totalMarks += SectionMarking.MarksFor(pattern, section.QuestionCount, types, rules, limit);
            sections.Add(new SectionWrite(
                sectionId,
                section.Name,
                section.Subject,
                sections.Count + 1,
                section.QuestionCount,
                section.DurationMinutes,
                limit,
                rules.Select(RuleToSave).ToList(),
                section.QuestionIds));
        }

        // Nothing said about the year keeps the year and the paper. 0 takes both away.
        var (examYear, paperNo) = draft.ExamYear switch
        {
            null => (existing?.ExamYear, existing?.PaperNo),
            0 => (null, null),
            _ => (draft.ExamYear, draft.PaperNo),
        };

        var write = new TestWrite(
            id ?? Guid.CreateVersion7(),
            id is null,
            seriesId,
            pattern.Code,
            draft.Name,
            kind,
            draft.DurationMinutes,
            questionCount,
            Math.Round(totalMarks, 2, MidpointRounding.AwayFromZero),
            status,
            draft.OpensAt,
            TestWindow.ClosesAt(draft.OpensAt, draft.DurationMinutes, draft.ClosesAt ?? existing?.ClosesAt),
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
            batchIds,
            review,
            examYear,
            paperNo);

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
        var rules = await _tests.GetSectionRulesAsync(tenantId, id, cancellationToken);
        var questions = await _tests.GetQuestionsAsync(tenantId, id, cancellationToken);
        var batchIds = await _tests.GetBatchIdsAsync(tenantId, id, cancellationToken);

        var own = await OwnSubjectsAsync(tenantId, cancellationToken);
        var canEdit = RefusalFor(own, test.Family, sections.Select(section => section.SubjectName)) is null;

        return test.ToDto(sections, rules, questions, batchIds, canEdit);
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

    private static SectionRuleWrite RuleToSave(SectionRule rule) => new(
        rule.QuestionType,
        rule.Marking.Correct,
        rule.Marking.Lost,
        rule.Unattempted,
        rule.Marking.PartialPerOption is not null,
        rule.Marking.PartialPerOption);

    /// <summary>
    /// Marks nobody chose by hand: a section is marked as the exam pattern says, as a paper of an earlier year did, or as it was
    /// saved before the pattern changed.
    /// </summary>
    private static Dictionary<string, string[]> MarkingProblems(TestDraftDto draft, ExamPattern pattern, ILookup<Guid, SectionRule> savedRules, IReadOnlyCollection<int> savedLimits)
    {
        var saved = savedRules.SelectMany(rules => rules).Select(rule => (rule.QuestionType, rule.Marking)).ToHashSet();
        var problems = new Dictionary<string, string[]>();
        for (var index = 0; index < draft.Sections.Count; index++)
        {
            var rules = (draft.Sections[index].Marking ?? []).Select(line => line.ToRule());
            if (rules.Any(rule => !saved.Contains((rule.QuestionType, rule.Marking)) && !SectionMarking.IsKnown(pattern, rule)))
            {
                problems[$"sections[{index}].marking"] = ["Use the marks of the exam pattern or of a paper of an earlier year."];
            }

            if (draft.Sections[index].MaxAttemptQuestions is { } limit && !savedLimits.Contains(limit) && !PaperTemplates.HasLimit(pattern.Code, limit))
            {
                problems[$"sections[{index}].maxAttemptQuestions"] = ["No paper of this exam counted this many answers in a section."];
            }
        }

        return problems;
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

            // With several sections for one subject, the type of the question decides which one it belongs to.
            var types = (section.Marking ?? []).Select(line => line.Type).ToHashSet(StringComparer.Ordinal);
            if (types.Contains(QuestionTypes.Single))
            {
                types.Add(QuestionTypes.Passage);
            }

            var split = draft.Sections.Count(other => string.Equals(other.Subject, section.Subject, StringComparison.OrdinalIgnoreCase)) > 1;
            var otherType = split && types.Count > 0 ? known.Count(question => !types.Contains(question.Type)) : 0;
            if (otherType > 0)
            {
                messages.Add(otherType == 1
                    ? "1 question is not of the type this section takes."
                    : $"{otherType} questions are not of the type this section takes.");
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
