using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Validators;

/// <summary>
/// The shape of a test being saved: values that are valid on their own. Whether the test is ready to be checked is the
/// readiness check's job, and whether the series and the questions exist is the service's, because both need more than
/// the request. The draft has already been through <c>Normalized()</c>, so nothing here is null.
/// A draft may be half done, so the duration only has to be a possible one here. The readiness check wants five minutes.
/// </summary>
public sealed class TestDraftValidator : AbstractValidator<TestDraftDto>
{
    public TestDraftValidator()
    {
        RuleFor(draft => draft.Name)
            .Must(name => name.Length >= TestLimits.MinNameLength)
            .WithMessage($"Give the test a name of at least {TestLimits.MinNameLength} characters.")
            .MaximumLength(TestLimits.MaxNameLength).WithMessage($"Use at most {TestLimits.MaxNameLength} characters.");

        RuleFor(draft => draft.Exam)
            .Must(ExamPatterns.IsKnown).WithMessage("Choose an exam: JEE Main, JEE Advanced, NEET UG, UPSC Prelims, SSC CGL or Bank PO.");

        RuleFor(draft => draft.DurationMinutes)
            .InclusiveBetween(1, TestLimits.MaxDurationMinutes)
            .WithMessage($"Enter a duration from 1 to {TestLimits.MaxDurationMinutes} minutes.");

        RuleFor(draft => draft.Languages)
            .Must(languages => languages.All(TestLanguages.IsValid)).WithMessage("Choose English (en) or Hindi (hi).")
            .Must(languages => languages.Distinct(StringComparer.Ordinal).Count() == languages.Count)
            .WithMessage("Each language can be listed once.");

        RuleFor(draft => draft.TimingMode)
            .Must(TimingModes.IsValid).WithMessage("Choose overall or sectional timing.");

        RuleFor(draft => draft.Rules.TabSwitchLimit)
            .InclusiveBetween(0, TestLimits.MaxTabSwitchLimit)
            .WithMessage($"Choose a limit from 0 to {TestLimits.MaxTabSwitchLimit}.");

        RuleFor(draft => draft.Sections)
            .Must(sections => sections.Count <= TestLimits.MaxSections)
            .WithMessage($"A test can have at most {TestLimits.MaxSections} sections.")
            .Must(NoQuestionTwice)
            .WithMessage("A question can be in a test only once.");

        RuleForEach(draft => draft.Sections).SetValidator(new BuilderSectionValidator());

        RuleFor(draft => draft.Kind)
            .Must(TestKinds.IsValid).WithMessage("Choose full, chapter or sectional.")
            .When(draft => draft.Kind is not null);

        RuleFor(draft => draft.AccessMode)
            .Must(AccessModes.IsValid).WithMessage("Choose free, series or batches.")
            .When(draft => draft.AccessMode is not null);

        RuleFor(draft => draft.MaxAttempts)
            .InclusiveBetween(1, TestLimits.MaxAttempts).WithMessage($"Choose from 1 to {TestLimits.MaxAttempts} attempts.")
            .When(draft => draft.MaxAttempts.HasValue);

        RuleFor(draft => draft.ResultsPolicy)
            .Must(ResultsPolicies.IsValid).WithMessage("Choose immediate, after_window or manual.")
            .When(draft => draft.ResultsPolicy is not null);

        RuleFor(draft => draft.BatchIds)
            .Must(ids => ids!.Count <= TestLimits.MaxBatchIds).WithMessage($"Choose at most {TestLimits.MaxBatchIds} batches.")
            .When(draft => draft.BatchIds is not null);

        RuleFor(draft => draft.ExamYear)
            .Must(year => year is 0 or (>= TestLimits.MinExamYear and <= TestLimits.MaxExamYear)).WithMessage("Enter the year of the paper, such as 2018.")
            .When(draft => draft.ExamYear.HasValue);

        RuleFor(draft => draft.PaperNo)
            .InclusiveBetween(1, TestLimits.MaxPaperNo).WithMessage($"Choose a paper number from 1 to {TestLimits.MaxPaperNo}.")
            .Must((draft, _) => draft.ExamYear is > 0).WithMessage("A paper number goes with a year.")
            .When(draft => draft.PaperNo.HasValue);
    }

    private static bool NoQuestionTwice(IReadOnlyList<BuilderSectionDto> sections)
    {
        var all = sections.SelectMany(section => section.QuestionIds).ToList();
        return all.Distinct().Count() == all.Count;
    }
}

public sealed class BuilderSectionValidator : AbstractValidator<BuilderSectionDto>
{
    public BuilderSectionValidator()
    {
        RuleFor(section => section.Name)
            .NotEmpty().WithMessage("Give the section a name.")
            .MaximumLength(TestLimits.MaxSectionNameLength).WithMessage($"Use at most {TestLimits.MaxSectionNameLength} characters.");

        RuleFor(section => section.Subject)
            .NotEmpty().WithMessage("Choose the subject the questions come from.")
            .MaximumLength(TestLimits.MaxSectionNameLength).WithMessage($"Use at most {TestLimits.MaxSectionNameLength} characters.");

        RuleFor(section => section.QuestionCount)
            .InclusiveBetween(1, TestLimits.MaxQuestionsPerSection)
            .WithMessage($"A section needs from 1 to {TestLimits.MaxQuestionsPerSection} questions.");

        RuleFor(section => section.DurationMinutes)
            .InclusiveBetween(1, TestLimits.MaxDurationMinutes)
            .WithMessage($"Enter a time limit from 1 to {TestLimits.MaxDurationMinutes} minutes.")
            .When(section => section.DurationMinutes.HasValue);

        RuleFor(section => section.Marking)
            .Must(lines => lines!.Select(line => line.Type).Distinct(StringComparer.Ordinal).Count() == lines!.Count)
            .WithMessage("Each type of question can be marked in one way in a section.")
            .When(section => section.Marking is not null);

        RuleForEach(section => section.Marking)
            .SetValidator(new SectionMarkingValidator())
            .When(section => section.Marking is not null);

        RuleFor(section => section.MaxAttemptQuestions)
            .Must((section, limit) => limit >= 1 && limit < section.QuestionCount)
            .WithMessage("The number of answers that count has to be smaller than the number of questions.")
            .When(section => section.MaxAttemptQuestions.HasValue);

        RuleFor(section => section.QuestionIds)
            .Must(ids => ids.Distinct().Count() == ids.Count).WithMessage("A question can be in a section only once.")
            .Must((section, ids) => ids.Count <= section.QuestionCount).WithMessage("This section has more questions than it needs.");
    }
}

public sealed class SectionMarkingValidator : AbstractValidator<SectionMarkingDto>
{
    public SectionMarkingValidator()
    {
        RuleFor(line => line.Type)
            .Must(QuestionTypes.IsValid).WithMessage("Choose single, multiple, numerical or passage.");

        RuleFor(line => line.Correct)
            .GreaterThan(0).WithMessage("A right answer has to give marks.")
            .LessThanOrEqualTo(100).WithMessage("Use at most 100 marks.");

        RuleFor(line => line.Wrong)
            .InclusiveBetween(-100, 0).WithMessage("The marks for a wrong answer are zero or less.");

        RuleFor(line => line.PartialPerOption)
            .Must((line, partial) => line.Type == QuestionTypes.Multiple && partial > 0 && partial < line.Correct)
            .WithMessage("Partial marks are for questions with more than one right option, and are less than the full marks.")
            .When(line => line.PartialPerOption.HasValue);
    }
}

public sealed class TestListQueryValidator : AbstractValidator<TestListQuery>
{
    public TestListQueryValidator()
    {
        RuleFor(query => query.Status)
            .Must(status => string.IsNullOrWhiteSpace(status) || status == "all" || TestStatuses.IsFilterable(status))
            .WithMessage("Use draft, to-check, approved, scheduled, live or ended.");

        RuleFor(query => query.SeriesId)
            .Must(id => string.IsNullOrWhiteSpace(id) || id == "all" || Guid.TryParse(id, out _))
            .WithMessage("Choose a series from the list.");

        RuleFor(query => query.ExamYear)
            .InclusiveBetween(TestLimits.MinExamYear, TestLimits.MaxExamYear).WithMessage("Enter a year such as 2018.")
            .When(query => query.ExamYear.HasValue);

        RuleFor(query => query.Search)
            .MaximumLength(200).WithMessage("The search is too long.");

        RuleFor(query => query.Page)
            .GreaterThanOrEqualTo(1).WithMessage("The page starts at 1.")
            .When(query => query.Page.HasValue);

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, TestLimits.MaxPageSize).WithMessage($"The page size is from 1 to {TestLimits.MaxPageSize}.")
            .When(query => query.PageSize.HasValue);
    }
}

public sealed class RequestChangesRequestValidator : AbstractValidator<RequestChangesRequest>
{
    public RequestChangesRequestValidator()
    {
        RuleFor(request => request.Note)
            .Must(note => !string.IsNullOrWhiteSpace(note)).WithMessage("Write what has to change.")
            .Must(note => (note ?? string.Empty).Trim().Length <= TestLimits.MaxReviewNoteLength).WithMessage($"Use at most {TestLimits.MaxReviewNoteLength} characters.");
    }
}

public sealed class AddQuestionsToTestRequestValidator : AbstractValidator<AddQuestionsToTestRequest>
{
    public AddQuestionsToTestRequestValidator()
    {
        RuleFor(request => request.QuestionIds)
            .Must(ids => ids.Count > 0).WithMessage("Choose at least one question.")
            .Must(ids => ids.Count <= TestLimits.MaxAddQuestionIds).WithMessage($"Add at most {TestLimits.MaxAddQuestionIds} questions at a time.");
    }
}
