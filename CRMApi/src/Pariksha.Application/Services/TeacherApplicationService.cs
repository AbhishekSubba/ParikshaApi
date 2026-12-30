using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Imports;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Teaching;

namespace Pariksha.Application.Services;

public sealed class TeacherApplicationService : ITeacherApplicationService
{
    private readonly ITeacherApplicationRepository _applications;
    private readonly ITaxonomyRepository _taxonomy;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<ApplyAsTeacherRequest> _applyValidator;
    private readonly IValidator<RejectTeacherRequest> _rejectValidator;

    public TeacherApplicationService(
        ITeacherApplicationRepository applications,
        ITaxonomyRepository taxonomy,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<ApplyAsTeacherRequest> applyValidator,
        IValidator<RejectTeacherRequest> rejectValidator)
    {
        _applications = applications;
        _taxonomy = taxonomy;
        _currentUser = currentUser;
        _clock = clock;
        _applyValidator = applyValidator;
        _rejectValidator = rejectValidator;
    }

    // ------------------------------------------------------------------ The person who applies

    public async Task<Result<MyTeacherApplicationDto>> ApplyAsync(ApplyAsTeacherRequest request, string? fileName, byte[] file, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request ??= new ApplyAsTeacherRequest();
        if (await _applyValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        if (file.Length == 0)
        {
            return Errors.ValidationField("document", "Choose the file of your degree.");
        }

        if (file.Length > DegreeDocument.MaxBytes)
        {
            return Errors.ValidationField("document", $"This file is larger than {DegreeDocument.MaxMegabytes} MB. Choose a smaller one.");
        }

        if (DegreeDocument.DetectType(file) is not { } contentType)
        {
            return Errors.ValidationField("document", "Upload a PDF, JPG or PNG file.");
        }

        var phone = PhoneNumbers.TryNormalize(request.Phone, out var digits) ? digits : null;
        var code = await _applications.SubmitAsync(
            tenantId,
            userId,
            new NewTeacherApplication(
                Guid.CreateVersion7(),
                request.Qualification.Trim(),
                request.Subjects.Trim(),
                request.Experience?.Trim() ?? string.Empty,
                phone,
                DegreeDocument.SafeFileName(fileName, contentType),
                contentType,
                file),
            cancellationToken);

        return code switch
        {
            "ok" => await GetMineAsync(cancellationToken),
            "already_pending" => Errors.ApplicationPending,
            "not_allowed" => Errors.ApplicationNotAllowed,
            _ => throw new InvalidOperationException($"fn_teacher_applications_submit answered '{code}'."),
        };
    }

    public async Task<Result<MyTeacherApplicationDto>> GetMineAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        var mine = await _applications.GetMineAsync(tenantId, userId, cancellationToken);
        return mine is null
            ? new MyTeacherApplicationDto()
            : new MyTeacherApplicationDto
            {
                Status = mine.Status,
                Qualification = mine.Qualification,
                Subjects = mine.SubjectsText,
                Note = mine.Status == ApplicationStatuses.Rejected ? mine.DecisionNote : null,
                AppliedAt = mine.CreatedAt,
                DecidedAt = mine.DecidedAt,
            };
    }

    // ------------------------------------------------------------------ The Admin who decides

    public async Task<Result<IReadOnlyList<TeacherApplicationDto>>> ListAsync(string? status, CancellationToken cancellationToken)
    {
        if (CheckAdmin(out var tenantId, out _) is { } refused)
        {
            return refused;
        }

        var wanted = string.IsNullOrWhiteSpace(status) ? null : status.Trim();
        if (wanted is not null && !ApplicationStatuses.IsValid(wanted))
        {
            return Errors.ValidationField("status", "Use pending, approved or rejected.");
        }

        var rows = await _applications.ListAsync(tenantId, wanted, cancellationToken);
        return Result<IReadOnlyList<TeacherApplicationDto>>.Success(rows.Select(row => new TeacherApplicationDto
        {
            Id = row.Id,
            Name = row.FullName,
            Email = row.Email,
            Qualification = row.Qualification,
            Subjects = row.SubjectsText,
            Experience = row.Experience,
            Phone = row.Phone,
            Status = row.Status,
            Note = row.DecisionNote,
            DecidedBy = row.DecidedByName,
            AppliedAt = row.CreatedAt,
            DecidedAt = row.DecidedAt,
            FileName = row.FileName,
            FileType = row.ContentType,
            FileSize = row.FileSize,
        }).ToList());
    }

    public async Task<Result<GeneratedFile>> GetDocumentAsync(Guid id, CancellationToken cancellationToken)
    {
        if (CheckAdmin(out var tenantId, out _) is { } refused)
        {
            return refused;
        }

        var document = await _applications.GetDocumentAsync(tenantId, id, cancellationToken);
        return document is null ? Errors.ApplicationNotFound : new GeneratedFile(document.FileName, document.ContentType, document.Content);
    }

    public async Task<Result> ApproveAsync(Guid id, ApproveTeacherRequest request, CancellationToken cancellationToken)
    {
        if (CheckAdmin(out var tenantId, out var actorId) is { } refused)
        {
            return refused;
        }

        var subjectIds = (request?.SubjectIds ?? []).Distinct().ToList();
        if (subjectIds.Count > 0)
        {
            var index = TaxonomyIndex.From(await _taxonomy.ListAsync(tenantId, cancellationToken));
            if (subjectIds.Any(subject => index.FindSubject(subject) is null))
            {
                return Errors.ValidationField("subjectIds", "Some of these subjects do not exist.");
            }
        }

        return Outcome(await _applications.DecideAsync(tenantId, actorId, id, approve: true, null, subjectIds, _clock.UtcNow, cancellationToken));
    }

    public async Task<Result> RejectAsync(Guid id, RejectTeacherRequest request, CancellationToken cancellationToken)
    {
        if (CheckAdmin(out var tenantId, out var actorId) is { } refused)
        {
            return refused;
        }

        request ??= new RejectTeacherRequest();
        if (await _rejectValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        return Outcome(await _applications.DecideAsync(tenantId, actorId, id, approve: false, request.Note.Trim(), [], _clock.UtcNow, cancellationToken));
    }

    /// <summary>The controller lets only admins in. This is the same rule again, because a degree is personal data.</summary>
    private Error? CheckAdmin(out Guid tenantId, out Guid actorId)
    {
        tenantId = _currentUser.TenantId ?? Guid.Empty;
        actorId = _currentUser.UserId ?? Guid.Empty;
        if (!Roles.IsAdmin(_currentUser.Role))
        {
            return Errors.Forbidden;
        }

        return tenantId == Guid.Empty || actorId == Guid.Empty ? Errors.TenantRequired : null;
    }

    private static Result Outcome(string code) => code switch
    {
        "ok" => Result.Success(),
        "not_found" => Errors.ApplicationNotFound,
        "already_decided" => Errors.ApplicationDecided,
        _ => throw new InvalidOperationException($"fn_teacher_applications_decide answered '{code}'."),
    };
}
