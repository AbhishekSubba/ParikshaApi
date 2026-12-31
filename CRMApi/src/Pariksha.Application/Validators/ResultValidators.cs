using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Attempts;
using Pariksha.Domain.Results;
using AlternateAnswers = Pariksha.Domain.Content.AlternateAnswers;
using QuestionLimits = Pariksha.Domain.Content.QuestionLimits;

namespace Pariksha.Application.Validators;

public sealed class ReportIssueRequestValidator : AbstractValidator<ReportIssueRequest>
{
    public ReportIssueRequestValidator()
    {
        RuleFor(request => request.Category)
            .Must(category => IssueCategories.IsValid(category))
            .WithMessage("Use wrong-key, wrong-solution, unclear, typo or other.");

        RuleFor(request => request.Note)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Please describe the problem in a few words.")
            .Must(note => note.Trim().Length >= IssueCategories.NoteMinLength)
            .WithMessage($"Write at least {IssueCategories.NoteMinLength} characters.")
            .Must(note => note.Trim().Length <= IssueCategories.NoteMaxLength)
            .WithMessage($"Keep it under {IssueCategories.NoteMaxLength} characters.");
    }
}

public sealed class AddBookmarkRequestValidator : AbstractValidator<AddBookmarkRequest>
{
    public AddBookmarkRequestValidator()
    {
        RuleFor(request => request.AttemptId).NotEmpty().WithMessage("Send the attempt id.");
        RuleFor(request => request.QuestionId).NotEmpty().WithMessage("Send the question id.");
    }
}

public sealed class UpdatePreferencesRequestValidator : AbstractValidator<UpdatePreferencesRequest>
{
    public UpdatePreferencesRequestValidator()
    {
        RuleFor(request => request.QuestionLanguage)
            .Must(language => AttemptLanguages.IsValid(language))
            .WithMessage("Choose English (en) or Hindi (hi).")
            .When(request => request.QuestionLanguage is not null);
    }
}

public sealed class CorrectKeyRequestValidator : AbstractValidator<CorrectKeyRequest>
{
    private static readonly string[] OptionLetters = Enumerable.Range(0, OptionKeys.MaxOptions).Select(OptionKeys.ForPosition).ToArray();

    public CorrectKeyRequestValidator()
    {
        RuleFor(request => request.Reason)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Say why the answer is being changed.")
            .Must(reason => reason.Trim().Length >= ResultLimits.CorrectionReasonMinLength)
            .WithMessage($"Write at least {ResultLimits.CorrectionReasonMinLength} characters.")
            .Must(reason => reason.Trim().Length <= ResultLimits.CorrectionReasonMaxLength)
            .WithMessage($"Keep it under {ResultLimits.CorrectionReasonMaxLength} characters.");

        RuleFor(request => request)
            .Must(request => HasKeys(request) != request.NumericAnswer.HasValue
                || (!HasKeys(request) && (request.AlternateAnswers is not null || request.MarksToAll.HasValue)))
            .OverridePropertyName("correctKeys")
            .WithMessage("Send the new correct options, or the new numerical answer, not both and not neither.");

        RuleFor(request => request.AlternateAnswers)
            .Cascade(CascadeMode.Stop)
            .Must(answers => answers!.Count <= AlternateAnswers.Max).WithMessage($"Add at most {AlternateAnswers.Max} other accepted answers.")
            .Must(answers => answers!.All(answer => AlternateAnswerRules.IsWellFormed(answer, OptionLetters)))
            .WithMessage("Each other accepted answer is a set of option letters from A to F, or a number.")
            .Must((request, answers) => !AlternateAnswerRules.RepeatsMain(
                answers!,
                request.CorrectKeys ?? [],
                request.NumericAnswer is { } value ? new NumericAnswerDto { Value = value, Tolerance = request.NumericTolerance ?? 0 } : null))
            .WithMessage("This is already the correct answer. Another accepted answer has to be a different one.")
            .When(request => request.AlternateAnswers is { Count: > 0 });

        RuleFor(request => request.CorrectKeys)
            .Must(keys => keys!.All(OptionKeys.IsValid)).WithMessage("Option keys run from A to F.")
            .Must(keys => keys!.Distinct(StringComparer.Ordinal).Count() == keys!.Count).WithMessage("Each option can be named once.")
            .When(request => HasKeys(request));

        RuleFor(request => request.NumericAnswer)
            .Must(value => double.IsFinite(value!.Value)).WithMessage("The answer must be a number.")
            .When(request => request.NumericAnswer.HasValue);

        RuleFor(request => request.NumericTolerance)
            .Must(value => double.IsFinite(value!.Value) && value.Value >= 0).WithMessage("The tolerance must be zero or more.")
            .When(request => request.NumericTolerance.HasValue);

        RuleFor(request => request.NumericTolerance)
            .Must(_ => false).WithMessage("A tolerance goes with a numerical answer.")
            .When(request => request.NumericTolerance.HasValue && !request.NumericAnswer.HasValue);

        // Whether anything is left of it once it is cleaned is checked by the service.
        RuleFor(request => request.Solution!.Html)
            .Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Write the solution, or leave it out to keep the one there is.")
            .MaximumLength(QuestionLimits.MaxHtmlLength).WithMessage("The solution is too long.")
            .When(request => request.Solution is not null)
            .OverridePropertyName("solution");
    }

    private static bool HasKeys(CorrectKeyRequest request) => request.CorrectKeys is { Count: > 0 };
}

public sealed class QuestionIssueQueryValidator : AbstractValidator<QuestionIssueQuery>
{
    public QuestionIssueQueryValidator()
    {
        RuleFor(query => query.Status)
            .Must(status => string.IsNullOrWhiteSpace(status) || status == "all" || IssueStatuses.IsValid(status))
            .WithMessage("Use open or resolved.");

        RuleFor(query => query.Category)
            .Must(category => string.IsNullOrWhiteSpace(category) || category == "all" || IssueCategories.IsValid(category))
            .WithMessage("Use wrong-key, wrong-solution, unclear, typo or other.");

        RuleFor(query => query.Page)
            .GreaterThanOrEqualTo(1).WithMessage("The page starts at 1.")
            .When(query => query.Page.HasValue);

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, ResultLimits.IssueMaxPageSize).WithMessage($"The page size is from 1 to {ResultLimits.IssueMaxPageSize}.")
            .When(query => query.PageSize.HasValue);
    }
}
