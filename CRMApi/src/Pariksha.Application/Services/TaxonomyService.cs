using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Imports;
using Pariksha.Application.Validators;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Services;

public sealed class TaxonomyService : ITaxonomyService
{
    private readonly ITaxonomyRepository _taxonomy;
    private readonly ISubjectAccess _subjectAccess;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<CreateSubjectRequest> _createSubjectValidator;
    private readonly IValidator<CreateTopicRequest> _createTopicValidator;
    private readonly IValidator<RenameRequest> _renameValidator;

    public TaxonomyService(
        ITaxonomyRepository taxonomy,
        ISubjectAccess subjectAccess,
        ICurrentUser currentUser,
        IValidator<CreateSubjectRequest> createSubjectValidator,
        IValidator<CreateTopicRequest> createTopicValidator,
        IValidator<RenameRequest> renameValidator)
    {
        _taxonomy = taxonomy;
        _subjectAccess = subjectAccess;
        _currentUser = currentUser;
        _createSubjectValidator = createSubjectValidator;
        _createTopicValidator = createTopicValidator;
        _renameValidator = renameValidator;
    }

    public async Task<Result<IReadOnlyList<TaxonomyExamDto>>> ListAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var index = TaxonomyIndex.From(await _taxonomy.ListAsync(tenantId, cancellationToken));
        IReadOnlyList<TaxonomyExamDto> exams = ExamFamilies.All
            .Select(family => new TaxonomyExamDto
            {
                Exam = family,
                Subjects = index.SubjectsOf(family)
                    .Select(subject => new TaxonomySubjectDto { Name = subject.Name, Topics = subject.TopicNames })
                    .ToList(),
            })
            .ToList();

        return Result<IReadOnlyList<TaxonomyExamDto>>.Success(exams);
    }

    public async Task<Result<IReadOnlyList<TaxonomyManageExamDto>>> ListForManagementAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var index = TaxonomyIndex.From(await _taxonomy.ListAsync(tenantId, cancellationToken));
        IReadOnlyList<TaxonomyManageExamDto> exams = ExamFamilies.All
            .Select(family => new TaxonomyManageExamDto
            {
                Exam = family,
                Subjects = index.SubjectsOf(family)
                    .Select(subject => new SubjectItemDto
                    {
                        Id = subject.Id,
                        Name = subject.Name,
                        Topics = subject.Topics.Select(topic => new TopicItemDto { Id = topic.Id, Name = topic.Name }).ToList(),
                    })
                    .ToList(),
            })
            .ToList();

        return Result<IReadOnlyList<TaxonomyManageExamDto>>.Success(exams);
    }

    public async Task<Result<SubjectItemDto>> CreateSubjectAsync(CreateSubjectRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var invalid = await _createSubjectValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        // A teacher who was limited to some subjects cannot add new ones.
        if (await _subjectAccess.GetAllowedAsync(tenantId, cancellationToken) is not null)
        {
            return Errors.SubjectNotAllowed;
        }

        var created = await _taxonomy.CreateSubjectAsync(tenantId, Guid.CreateVersion7(), request.Exam, request.Name.Trim(), cancellationToken);
        if (created.IsFailure)
        {
            return created.Error;
        }

        return new SubjectItemDto { Id = created.Value.Id, Name = created.Value.Name, Topics = [] };
    }

    public async Task<Result> RenameSubjectAsync(Guid id, RenameRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var invalid = await _renameValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        if (await _subjectAccess.GetAllowedAsync(tenantId, cancellationToken) is not null)
        {
            return Errors.SubjectNotAllowed;
        }

        return await _taxonomy.RenameSubjectAsync(tenantId, id, request.Name.Trim(), cancellationToken);
    }

    public async Task<Result> RemoveSubjectAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        if (await _subjectAccess.GetAllowedAsync(tenantId, cancellationToken) is not null)
        {
            return Errors.SubjectNotAllowed;
        }

        return await _taxonomy.RemoveSubjectAsync(tenantId, id, cancellationToken);
    }

    public async Task<Result<TopicItemDto>> CreateTopicAsync(Guid subjectId, CreateTopicRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var invalid = await _createTopicValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        // A limited teacher can add topics, but only to the subjects they were given.
        var allowed = await _subjectAccess.GetAllowedAsync(tenantId, cancellationToken);
        if (allowed is not null && !allowed.Contains(subjectId))
        {
            return Errors.SubjectNotAllowed;
        }

        var created = await _taxonomy.CreateTopicAsync(tenantId, Guid.CreateVersion7(), subjectId, request.Name.Trim(), cancellationToken);
        if (created.IsFailure)
        {
            return created.Error;
        }

        return new TopicItemDto { Id = created.Value.Id, Name = created.Value.Name };
    }

    public async Task<Result> RenameTopicAsync(Guid id, RenameRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var invalid = await _renameValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var allowedTopic = await CheckTopicAccessAsync(tenantId, id, cancellationToken);
        if (allowedTopic.IsFailure)
        {
            return allowedTopic;
        }

        return await _taxonomy.RenameTopicAsync(tenantId, id, request.Name.Trim(), cancellationToken);
    }

    public async Task<Result> RemoveTopicAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var allowedTopic = await CheckTopicAccessAsync(tenantId, id, cancellationToken);
        if (allowedTopic.IsFailure)
        {
            return allowedTopic;
        }

        return await _taxonomy.RemoveTopicAsync(tenantId, id, cancellationToken);
    }

    /// <summary>A topic is found, and a limited teacher owns its subject.</summary>
    private async Task<Result> CheckTopicAccessAsync(Guid tenantId, Guid topicId, CancellationToken cancellationToken)
    {
        var subjectId = await _taxonomy.GetSubjectIdOfTopicAsync(tenantId, topicId, cancellationToken);
        if (subjectId is null)
        {
            return Errors.TopicNotFound;
        }

        var allowed = await _subjectAccess.GetAllowedAsync(tenantId, cancellationToken);
        return allowed is not null && !allowed.Contains(subjectId.Value) ? Errors.SubjectNotAllowed : Result.Success();
    }
}
