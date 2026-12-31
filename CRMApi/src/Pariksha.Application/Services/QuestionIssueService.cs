using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Results;

namespace Pariksha.Application.Services;

public sealed class QuestionIssueService : IQuestionIssueService
{
    private readonly IResultRepository _results;
    private readonly ISubjectAccess _subjectAccess;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<QuestionIssueQuery> _validator;

    public QuestionIssueService(
        IResultRepository results,
        ISubjectAccess subjectAccess,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<QuestionIssueQuery> validator)
    {
        _results = results;
        _subjectAccess = subjectAccess;
        _currentUser = currentUser;
        _clock = clock;
        _validator = validator;
    }

    public async Task<Result<PagedResult<QuestionIssueDto>>> ListAsync(QuestionIssueQuery query, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        query ??= new QuestionIssueQuery();
        var invalid = await _validator.CheckAsync(query, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var page = query.Page ?? 1;
        var pageSize = query.PageSize ?? ResultLimits.IssuePageSize;
        var status = string.IsNullOrWhiteSpace(query.Status) || query.Status == "all" ? null : query.Status;
        var category = string.IsNullOrWhiteSpace(query.Category) || query.Category == "all" ? null : query.Category;

        // A teacher limited to some subjects reads the reports on those subjects only.
        var allowed = await _subjectAccess.GetAllowedAsync(tenantId, cancellationToken);
        var rows = await _results.GetIssuesAsync(tenantId, status, category, allowed?.ToArray(), (page - 1) * pageSize, pageSize, cancellationToken);

        var items = rows
            .Select(row => new QuestionIssueDto
            {
                Id = row.Id,
                QuestionId = row.QuestionId,
                QuestionCode = ContentMappers.CodeOf(row.QuestionNo),
                StemPreview = row.StemPreview,
                Subject = row.Subject,
                Topic = row.Topic,
                TestName = row.TestName,
                Category = row.Category,
                Note = row.Note,
                StudentName = row.StudentName,
                Status = row.Status,
                CreatedAt = row.CreatedAt,
            })
            .ToList();

        return new PagedResult<QuestionIssueDto>(items, rows.Count == 0 ? 0 : rows[0].TotalCount, page, pageSize);
    }

    public async Task<Result> ResolveAsync(Guid issueId, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        var allowed = await _subjectAccess.GetAllowedAsync(tenantId, cancellationToken);
        var code = await _results.ResolveIssueAsync(tenantId, issueId, userId, allowed?.ToArray(), _clock.UtcNow, cancellationToken);

        return code switch
        {
            "ok" => Result.Success(),
            "not_found" => Errors.IssueNotFound,
            _ => throw new InvalidOperationException($"fn_issues_resolve returned an unexpected result: '{code}'."),
        };
    }
}
