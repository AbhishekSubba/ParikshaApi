using Pariksha.Application.Dtos;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Catalog;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Mapping;

/// <summary>Turns tests, series and coupons into the DTOs the React app reads, and tidies a draft that arrives with parts missing.</summary>
public static class AssessmentMappers
{
    // ------------------------------------------------------------------ Drafts

    /// <summary>
    /// A request body can leave out parts or send null for them, even where the type says they are always there.
    /// This fills those in, so the validators and the service never meet a null.
    /// </summary>
    public static TestDraftDto Normalized(this TestDraftDto? draft)
    {
        if (draft is null)
        {
            return new TestDraftDto();
        }

        return draft with
        {
            Name = (draft.Name ?? string.Empty).Trim(),
            SeriesId = (draft.SeriesId ?? string.Empty).Trim(),
            Exam = (draft.Exam ?? string.Empty).Trim(),
            Languages = (draft.Languages ?? []).Where(language => language is not null).ToList(),
            TimingMode = string.IsNullOrWhiteSpace(draft.TimingMode) ? TimingModes.Overall : draft.TimingMode.Trim(),
            Sections = (draft.Sections ?? []).Where(section => section is not null).Select(NormalizedSection).ToList(),
            Rules = draft.Rules ?? new TestRulesDto(),
            Kind = Blank(draft.Kind),
            AccessMode = Blank(draft.AccessMode),
            ResultsPolicy = Blank(draft.ResultsPolicy),
            BatchIds = draft.BatchIds?.ToList(),
        };
    }

    private static BuilderSectionDto NormalizedSection(BuilderSectionDto section) => section with
    {
        Id = (section.Id ?? string.Empty).Trim(),
        Name = (section.Name ?? string.Empty).Trim(),
        Subject = (section.Subject ?? string.Empty).Trim(),
        Marking = section.Marking is { Count: > 0 }
            ? section.Marking.Where(line => line is not null).Select(line => line with { Type = (line.Type ?? string.Empty).Trim() }).ToList()
            : null,
        QuestionIds = (section.QuestionIds ?? []).ToList(),
    };

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // ------------------------------------------------------------------ Tests

    public static AdminTestRowDto ToDto(this TestRow row) => new()
    {
        Id = row.Id,
        Name = row.Name,
        SeriesId = row.SeriesId?.ToString() ?? string.Empty,
        SeriesName = row.SeriesName ?? string.Empty,
        Exam = row.ExamCode,
        Status = TestStatuses.ToClient(row.Status),
        OpensAt = row.OpensAt,
        DurationMinutes = row.DurationMinutes,
        TotalQuestions = row.TotalQuestions,
        AddedQuestions = row.AddedQuestions,
        Registered = row.Registered,
        UpdatedBy = row.UpdatedByName ?? string.Empty,
        ReviewStatus = row.ReviewStatus,
        ExamYear = row.ExamYear,
        PaperNo = row.PaperNo,
    };

    public static QuestionListItemDto ToListItem(this TestQuestionRecord question) => new()
    {
        Id = question.Id,
        Code = ContentMappers.CodeOf(question.QuestionNo),
        StemPreview = question.StemPreview,
        Exam = question.Family,
        Subject = question.SubjectName,
        Topic = question.TopicName,
        Type = question.Type,
        Difficulty = question.Difficulty,
        Marking = ContentMappers.MarkingOf(question.MarksCorrect, question.MarksLost),
        UsedInTests = question.UsedInTests,
        UpdatedAt = question.UpdatedOn,
        Status = question.Status,
    };

    public static TestDetailDto ToDto(
        this TestRecord test,
        IReadOnlyList<TestSectionRecord> sections,
        IReadOnlyList<SectionRuleRecord> rules,
        IReadOnlyList<TestQuestionRecord> questions,
        IReadOnlyList<Guid> batchIds,
        bool canEdit)
    {
        var pattern = ExamPatterns.Find(test.ExamCode);

        return new TestDetailDto
        {
            Id = test.Id,
            Name = test.Name,
            SeriesId = test.SeriesId?.ToString() ?? string.Empty,
            Exam = test.ExamCode,
            OpensAt = test.OpensAt,
            DurationMinutes = test.DurationMinutes,
            Languages = test.Languages,
            TimingMode = test.TimingMode,
            Sections = sections
                .OrderBy(section => section.DisplayOrder)
                .Select(section => new BuilderSectionDto
                {
                    Id = section.Id.ToString(),
                    Name = section.Name,
                    Subject = section.SubjectName,
                    QuestionCount = section.QuestionCount,
                    DurationMinutes = section.DurationMinutes,
                    Marking = MarkingOf(rules.Where(rule => rule.SectionId == section.Id).Select(rule => rule.ToRule()).ToList()),
                    MaxAttemptQuestions = section.MaxAttemptQuestions,
                    QuestionIds = questions
                        .Where(question => question.SectionId == section.Id)
                        .OrderBy(question => question.DisplayOrder)
                        .Select(question => question.Id)
                        .ToList(),
                })
                .ToList(),
            Rules = new TestRulesDto
            {
                ShuffleQuestions = test.ShuffleQuestions,
                ShuffleOptions = test.ShuffleOptions,
                WarnOnTabSwitch = test.WarnOnTabSwitch,
                TabSwitchLimit = test.TabSwitchLimit,
                ShowAnswersAfterTest = test.ShowAnswersAfterTest,
                AllowPause = test.AllowPause,
            },
            Status = TestStatuses.ToClient(test.Status),
            Registered = test.Registered,
            TotalMarks = test.TotalMarks,
            Questions = questions.Select(question => question.ToListItem()).ToList(),
            Marking = pattern is null
                ? new Dictionary<string, MarkingSchemeDto>()
                : pattern.Marking.ToDictionary(
                    pair => pair.Key,
                    pair => ContentMappers.MarkingOf(pair.Value.Correct, pair.Value.Lost)),
            Kind = test.Kind,
            ClosesAt = test.ClosesAt,
            EndAtWindowClose = test.EndAtWindowClose,
            AccessMode = test.AccessMode,
            MaxAttempts = test.MaxAttempts,
            ResultsPolicy = test.ResultsPolicy,
            BatchIds = batchIds,
            ReviewStatus = test.ReviewStatus,
            ReviewNote = test.ReviewNote,
            ReviewedBy = test.ReviewedByName ?? string.Empty,
            SubmittedAt = test.SubmittedAt,
            CanEdit = canEdit,
            ExamYear = test.ExamYear,
            PaperNo = test.PaperNo,
        };
    }

    public static SectionRule ToRule(this SectionRuleRecord record) => new(
        record.QuestionType,
        new MarkingPattern(record.MarksCorrect, record.MarksNegative, record.PartialMarking ? record.PartialMarksPerOption : null),
        record.UnattemptedMarks);

    public static SectionRule ToRule(this SectionMarkingDto line) =>
        new(line.Type, new MarkingPattern(line.Correct, Math.Abs(line.Wrong), line.PartialPerOption));

    /// <summary>One line for each type. A passage line that says the same as the single one is left out. Null when nothing is saved.</summary>
    private static List<SectionMarkingDto>? MarkingOf(List<SectionRule> rules)
    {
        var single = rules.Find(rule => rule.QuestionType == QuestionTypes.Single)?.Marking;
        var lines = QuestionTypes.All
            .SelectMany(type => rules.Where(rule => rule.QuestionType == type))
            .Where(rule => rule.QuestionType != QuestionTypes.Passage || rule.Marking != single)
            .Select(rule => new SectionMarkingDto
            {
                Type = rule.QuestionType,
                Correct = rule.Marking.Correct,
                Wrong = rule.Marking.Lost == 0 ? 0 : -rule.Marking.Lost,
                PartialPerOption = rule.Marking.PartialPerOption,
            })
            .ToList();

        return lines.Count == 0 ? null : lines;
    }

    // ------------------------------------------------------------------ Series

    public static TestSeriesDto ToPublicDto(this SeriesRecord series) => new()
    {
        Id = series.Id,
        Slug = series.Slug,
        Name = series.Name,
        Exam = series.ExamCode,
        Kind = series.Kind,
        Tagline = series.Tagline,
        TestCount = series.TestCount,
        FreeTestCount = series.FreeTestCount,
        Price = series.Price,
        Mrp = series.Mrp,
        ValidityMonths = series.ValidityMonths,
        Status = series.Status,
        Enrolled = series.Enrolled,
        Features = series.Features,
        Languages = LanguagesOf(series),
        TestSummary = SeriesText.TestSummary(series.FullCount, series.ChapterCount, series.SectionalCount),
        NextTestAt = series.NextTestAt,
        StartsAt = series.StartsAt,
    };

    public static AdminSeriesDto ToAdminDto(this SeriesRecord series, IEnumerable<CouponRecord> coupons) => new()
    {
        Id = series.Id,
        Slug = series.Slug,
        Name = series.Name,
        Exam = series.ExamCode,
        Kind = series.Kind,
        Tagline = series.Tagline,
        TestCount = series.TestCount,
        FreeTestCount = series.FreeTestCount,
        Price = series.Price,
        Mrp = series.Mrp,
        ValidityMonths = series.ValidityMonths,
        Status = series.Status,
        Enrolled = series.Enrolled,
        Features = series.Features,
        Languages = LanguagesOf(series),
        TestSummary = SeriesText.TestSummary(series.FullCount, series.ChapterCount, series.SectionalCount),
        NextTestAt = series.NextTestAt,
        StartsAt = series.StartsAt,
        Coupons = coupons.Select(coupon => coupon.ToDto()).ToList(),
    };

    public static TestSeriesDetailDto ToDetailDto(this SeriesRecord series, IReadOnlyList<SeriesTestRecord> tests) => new()
    {
        Id = series.Id,
        Slug = series.Slug,
        Name = series.Name,
        Exam = series.ExamCode,
        Kind = series.Kind,
        Tagline = series.Tagline,
        TestCount = series.TestCount,
        FreeTestCount = series.FreeTestCount,
        Price = series.Price,
        Mrp = series.Mrp,
        ValidityMonths = series.ValidityMonths,
        Status = series.Status,
        Enrolled = series.Enrolled,
        Features = series.Features,
        Languages = LanguagesOf(series),
        TestSummary = SeriesText.TestSummary(series.FullCount, series.ChapterCount, series.SectionalCount),
        NextTestAt = series.NextTestAt,
        StartsAt = series.StartsAt,
        Description = string.IsNullOrWhiteSpace(series.DescriptionHtml) ? series.Tagline : series.DescriptionHtml,

        // The tests come back by opening date, so the first few are the free ones.
        Tests = tests
            .Where(test => test.OpensAt is not null)
            .Select((test, index) => new SeriesTestPreviewDto
            {
                Id = test.Id,
                Name = test.Name,
                Kind = test.Kind,
                IsFree = series.Kind == SeriesKinds.PreviousYear || index < series.FreeTestCount,
                OpensAt = test.OpensAt!.Value,
                ClosesAt = test.ClosesAt,
                QuestionCount = test.QuestionCount,
                DurationMinutes = test.DurationMinutes,
                ExamYear = test.ExamYear,
                PaperNo = test.PaperNo,
            })
            .ToList(),
    };

    public static SeriesOptionDto ToDto(this SeriesOptionRecord option) => new()
    {
        Id = option.Id,
        Name = option.Name,
        Exam = option.ExamCode,
        Kind = option.Kind,
    };

    public static AdminSeriesSummaryDto ToDto(this SeriesSummaryRecord summary) => new()
    {
        SeriesCount = summary.SeriesCount,
        Enrolments = summary.Enrolments,
        EarnedThisYear = summary.EarnedThisYear,
    };

    public static CouponDto ToDto(this CouponRecord coupon) => new()
    {
        Code = coupon.Code,
        PercentOff = coupon.Kind == CouponKinds.Percent ? coupon.Value : null,
        AmountOff = coupon.Kind == CouponKinds.Amount ? coupon.Value : null,
        Used = coupon.UsedCount,
        EndsOn = coupon.EndsAt is { } endsAt ? CouponDates.EndsOnFor(endsAt) : null,
    };

    public static CouponTerms ToTerms(this CouponRecord coupon) => new(
        coupon.SeriesId,
        coupon.Kind,
        coupon.Value,
        coupon.UsedCount,
        coupon.MaxUses,
        coupon.Active,
        coupon.StartsAt,
        coupon.EndsAt);

    /// <summary>A series with no tests yet has no languages of its own, so it shows the ones its exam is held in.</summary>
    private static IReadOnlyList<string> LanguagesOf(SeriesRecord series) =>
        series.Languages.Length > 0
            ? series.Languages
            : ExamPatterns.Find(series.ExamCode)?.Languages ?? [];
}
