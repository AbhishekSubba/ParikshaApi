using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Imports;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Content;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Services;

public sealed class QuestionService : IQuestionService
{
    private readonly IQuestionRepository _questions;
    private readonly ITaxonomyRepository _taxonomy;
    private readonly ISubjectAccess _subjectAccess;
    private readonly IRichTextSanitizer _sanitizer;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<SaveQuestionRequest> _saveValidator;
    private readonly IValidator<QuestionInputDto> _inputValidator;
    private readonly IValidator<BulkQuestionRequest> _bulkValidator;
    private readonly IValidator<QuestionQuery> _queryValidator;

    public QuestionService(
        IQuestionRepository questions,
        ITaxonomyRepository taxonomy,
        ISubjectAccess subjectAccess,
        IRichTextSanitizer sanitizer,
        ICurrentUser currentUser,
        IValidator<SaveQuestionRequest> saveValidator,
        IValidator<QuestionInputDto> inputValidator,
        IValidator<BulkQuestionRequest> bulkValidator,
        IValidator<QuestionQuery> queryValidator)
    {
        _questions = questions;
        _taxonomy = taxonomy;
        _subjectAccess = subjectAccess;
        _sanitizer = sanitizer;
        _currentUser = currentUser;
        _saveValidator = saveValidator;
        _inputValidator = inputValidator;
        _bulkValidator = bulkValidator;
        _queryValidator = queryValidator;
    }

    // ------------------------------------------------------------------ Reading

    public async Task<Result<QuestionBankPageDto>> ListAsync(QuestionQuery query, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var invalid = await _queryValidator.CheckAsync(query, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? QuestionLimits.DefaultPageSize;
        var filter = new QuestionFilter(
            Filter(query.Exam),
            Filter(query.Subject),
            Filter(query.Topic),
            Filter(query.Type),
            Filter(query.Difficulty),
            Filter(query.Status),
            string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            (page - 1) * pageSize,
            pageSize);

        var found = await _questions.ListAsync(tenantId, filter, cancellationToken);
        var counts = await _questions.GetCountsAsync(tenantId, cancellationToken);

        return new QuestionBankPageDto
        {
            Items = found.Items.Select(item => item.ToDto()).ToList(),
            Total = found.Total,
            Page = page,
            PageSize = pageSize,
            Counts = counts.ToDto(),
        };
    }

    public async Task<Result<QuestionDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        return await LoadAsync(tenantId, id, replaces: null, cancellationToken);
    }

    // ------------------------------------------------------------------ Writing

    public async Task<Result<QuestionDetailDto>> CreateAsync(SaveQuestionRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        var prepared = await PrepareAsync(tenantId, request, cancellationToken);
        if (prepared.IsFailure)
        {
            return prepared.Error;
        }

        var allowed = await _subjectAccess.GetAllowedAsync(tenantId, cancellationToken);
        if (allowed is not null && !allowed.Contains(prepared.Value.SubjectId))
        {
            return Errors.SubjectNotAllowed;
        }

        var id = Guid.CreateVersion7();
        var created = await _questions.CreateAsync(
            tenantId, userId, id, prepared.Value.Write, Guid.CreateVersion7(), copiedFromId: null, supersedesId: null, cancellationToken);
        if (created.IsFailure)
        {
            return created.Error;
        }

        return await LoadAsync(tenantId, id, replaces: null, cancellationToken);
    }

    public async Task<Result<QuestionDetailDto>> UpdateAsync(Guid id, SaveQuestionRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        var prepared = await PrepareAsync(tenantId, request, cancellationToken);
        if (prepared.IsFailure)
        {
            return prepared.Error;
        }

        var existing = await _questions.GetAsync(tenantId, id, cancellationToken);
        if (existing is null)
        {
            return Errors.QuestionNotFound;
        }

        // A limited teacher needs the subject the question is in now and the subject it will be in.
        var allowed = await _subjectAccess.GetAllowedAsync(tenantId, cancellationToken);
        if (allowed is not null)
        {
            var currentSubjects = await _questions.GetSubjectIdsAsync(tenantId, [id], cancellationToken);
            if (currentSubjects.Any(subjectId => !allowed.Contains(subjectId)) || !allowed.Contains(prepared.Value.SubjectId))
            {
                return Errors.SubjectNotAllowed;
            }
        }

        // What an Admin checked is what students get, so a teacher cannot change a question behind an approved test.
        if (_currentUser.Role == Roles.Teacher && await _questions.IsInCheckedTestAsync(tenantId, id, cancellationToken))
        {
            return Errors.QuestionInCheckedTest;
        }

        // An edit that says nothing about the other accepted answers keeps them, unless the question changed its type.
        var write = prepared.Value.Write;
        var input = request.Question!;
        if (input.AlternateAnswers is null && existing.Type == write.Type)
        {
            write = write with { Alternates = AlternateAnswers.Parse(existing.AlternateAnswers) };
        }

        if (input.MarksToAll is null)
        {
            write = write with { MarksToAll = existing.MarksToAll };
        }

        var usage = await _questions.GetUsageAsync(tenantId, id, cancellationToken);
        var keyChanged = !existing.ToAnswerKey().SameAs(write.ToAnswerKey());

        if (usage is { IsLocked: true } && keyChanged)
        {
            // Students have attempted a test that uses this question. Changing how it is marked would change
            // their results, so the changed question is saved as a new one and the old one is archived.
            var newId = Guid.CreateVersion7();
            var replaced = await _questions.CreateAsync(
                tenantId, userId, newId, write, Guid.CreateVersion7(), copiedFromId: id, supersedesId: id, cancellationToken);
            if (replaced.IsFailure)
            {
                return replaced.Error;
            }

            return await LoadAsync(tenantId, newId, replaces: id, cancellationToken);
        }

        var updated = await _questions.UpdateAsync(tenantId, userId, id, write, Guid.CreateVersion7(), cancellationToken);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        return await LoadAsync(tenantId, id, replaces: null, cancellationToken);
    }

    public async Task<Result<BulkQuestionResultDto>> BulkAsync(BulkQuestionRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        var invalid = await _bulkValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var ids = request.Ids.Distinct().ToList();

        var allowed = await _subjectAccess.GetAllowedAsync(tenantId, cancellationToken);
        if (allowed is not null)
        {
            var scope = await CheckBulkScopeAsync(tenantId, ids, allowed, request, cancellationToken);
            if (scope.IsFailure)
            {
                return scope.Error;
            }
        }

        int affected;
        switch (request.Action)
        {
            case "archive":
                affected = await _questions.ArchiveAsync(tenantId, userId, ids, cancellationToken);
                break;
            case "duplicate":
                affected = await _questions.DuplicateAsync(tenantId, userId, ids, ids.Select(_ => Guid.CreateVersion7()).ToList(), cancellationToken);
                break;
            default:
                affected = await _questions.ChangeTopicAsync(tenantId, userId, ids, request.Subject!.Trim(), request.Topic!.Trim(), cancellationToken);
                break;
        }

        return new BulkQuestionResultDto { Affected = affected };
    }

    // ------------------------------------------------------------------ Helpers

    private sealed record Prepared(QuestionWrite Write, Guid SubjectId);

    /// <summary>
    /// Checks a request and turns it into what the database stores: names become ids, rich text is cleaned,
    /// the plain text and its fingerprint are worked out, and a question that is being published must pass the checklist.
    /// </summary>
    private async Task<Result<Prepared>> PrepareAsync(Guid tenantId, SaveQuestionRequest request, CancellationToken cancellationToken)
    {
        var invalidRequest = await _saveValidator.CheckAsync(request, cancellationToken);
        if (invalidRequest is not null)
        {
            return invalidRequest;
        }

        var input = request.Question!.Normalized();
        var invalid = await _inputValidator.CheckAsync(input, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var resolved = await _taxonomy.ResolveAsync(tenantId, input.Exam, input.Subject, input.Topic, cancellationToken);
        if (resolved is null)
        {
            return Errors.ValidationField("subject", $"\"{input.Subject}\" is not a subject of {ExamFamilies.Label(input.Exam)}. Choose one from the list.");
        }

        if (resolved.TopicId is not { } topicId)
        {
            return Errors.ValidationField("topic", $"\"{input.Topic}\" is not a topic of {resolved.SubjectName}. Choose one from the list.");
        }

        var stemHtml = _sanitizer.Sanitize(input.Stem.Html);
        var solutionHtml = _sanitizer.Sanitize(input.Solution.Html);
        var usesOptions = QuestionTypes.UsesOptions(input.Type);

        var options = usesOptions
            ? input.Options
                .OrderBy(option => option.Key, StringComparer.Ordinal)
                .Select((option, position) => new OptionWrite(
                    option.Key,
                    _sanitizer.Sanitize(option.Text.Html),
                    input.CorrectKeys.Contains(option.Key),
                    position + 1))
                .ToList()
            : new List<OptionWrite>();

        PassageWrite? passage = null;
        if (input.Type == QuestionTypes.Passage)
        {
            passage = new PassageWrite(input.Passage?.Title ?? string.Empty, _sanitizer.Sanitize(input.Passage?.Body.Html));
        }

        var isNumerical = input.Type == QuestionTypes.Numerical;
        double? numericAnswer = isNumerical ? input.NumericAnswer?.Value : null;
        double? numericTolerance = numericAnswer is null ? null : input.NumericAnswer!.Tolerance;

        if (request.Status == QuestionStatuses.Published)
        {
            var missing = QuestionChecklist.Missing(new ChecklistInput(
                input.Type,
                stemHtml,
                solutionHtml,
                options.Select(option => new ChecklistOption(option.Key, option.Html, option.Correct)).ToList(),
                numericAnswer is not null,
                passage is not null,
                passage?.BodyHtml ?? string.Empty));

            if (missing.Count > 0)
            {
                return Errors.QuestionIncomplete(missing);
            }
        }

        var stemText = RichTextRules.ToPlainText(stemHtml);
        var write = new QuestionWrite(
            input.Exam,
            resolved.SubjectId,
            topicId,
            input.Type,
            input.Difficulty,
            stemHtml,
            stemText,
            RichTextRules.StemHash(stemText),
            solutionHtml,
            input.Marking.Correct,
            Math.Abs(input.Marking.Wrong),
            numericAnswer,
            numericTolerance,
            input.Figure?.Src,
            input.Figure?.Alt,
            input.Figure?.Caption,
            request.Status,
            options,
            passage,
            input.AlternateAnswers.ToAlternates() ?? [],
            input.MarksToAll ?? false);

        return new Prepared(write, resolved.SubjectId);
    }

    private async Task<Result<QuestionDetailDto>> LoadAsync(Guid tenantId, Guid id, Guid? replaces, CancellationToken cancellationToken)
    {
        var record = await _questions.GetAsync(tenantId, id, cancellationToken);
        if (record is null)
        {
            return Errors.QuestionNotFound;
        }

        var usage = await _questions.GetUsageAsync(tenantId, id, cancellationToken);
        return record.ToDto(replaces, usage is { IsLocked: true });
    }

    /// <summary>A limited teacher may only change questions in their own subjects, and move them only to their own subjects.</summary>
    private async Task<Result> CheckBulkScopeAsync(
        Guid tenantId,
        IReadOnlyCollection<Guid> ids,
        IReadOnlySet<Guid> allowed,
        BulkQuestionRequest request,
        CancellationToken cancellationToken)
    {
        var sourceSubjects = (await _questions.GetSubjectIdsAsync(tenantId, ids, cancellationToken)).Distinct().ToList();
        if (sourceSubjects.Any(subjectId => !allowed.Contains(subjectId)))
        {
            return Errors.SubjectNotAllowed;
        }

        if (request.Action != "change-topic")
        {
            return Result.Success();
        }

        // The target subject is matched by name inside each question's exam group, so check each of those groups.
        var index = TaxonomyIndex.From(await _taxonomy.ListAsync(tenantId, cancellationToken));
        foreach (var family in sourceSubjects.Select(index.FamilyOf).Where(family => family is not null).Distinct())
        {
            var target = index.FindSubject(family!, request.Subject!);
            if (target is not null && !allowed.Contains(target.Id))
            {
                return Errors.SubjectNotAllowed;
            }
        }

        return Result.Success();
    }

    /// <summary>The React filters send nothing, or "all", for no filter.</summary>
    private static string? Filter(string? value) =>
        string.IsNullOrWhiteSpace(value) || value == "all" ? null : value.Trim();
}
