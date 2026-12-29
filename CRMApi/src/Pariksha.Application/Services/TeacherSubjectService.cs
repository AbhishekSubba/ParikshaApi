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

public sealed class TeacherSubjectService : ITeacherSubjectService
{
    private readonly ITeacherSubjectRepository _teacherSubjects;
    private readonly IStaffRepository _staff;
    private readonly ITaxonomyRepository _taxonomy;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<SetTeacherSubjectsRequest> _validator;

    public TeacherSubjectService(
        ITeacherSubjectRepository teacherSubjects,
        IStaffRepository staff,
        ITaxonomyRepository taxonomy,
        ICurrentUser currentUser,
        IValidator<SetTeacherSubjectsRequest> validator)
    {
        _teacherSubjects = teacherSubjects;
        _staff = staff;
        _taxonomy = taxonomy;
        _currentUser = currentUser;
        _validator = validator;
    }

    public async Task<Result<TeacherSubjectsDto>> GetAsync(Guid teacherId, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var teacher = await _staff.GetAsync(tenantId, teacherId, cancellationToken);
        if (teacher is null)
        {
            return Errors.StaffNotFound;
        }

        return ToSubjectsDto(await _teacherSubjects.ListAsync(tenantId, teacherId, cancellationToken));
    }

    public async Task<Result<TeacherSubjectsDto>> SetAsync(Guid teacherId, SetTeacherSubjectsRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var invalid = await _validator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var teacher = await _staff.GetAsync(tenantId, teacherId, cancellationToken);
        if (teacher is null)
        {
            return Errors.StaffNotFound;
        }

        if (teacher.Role != Roles.Teacher)
        {
            return Errors.ValidationField("subjectIds", "Only a teacher can be limited to some subjects.");
        }

        var wanted = request.SubjectIds.Distinct().ToList();
        if (wanted.Count > 0)
        {
            var index = TaxonomyIndex.From(await _taxonomy.ListAsync(tenantId, cancellationToken));
            if (wanted.Any(id => index.FindSubject(id) is null))
            {
                return Errors.ValidationField("subjectIds", "Some of these subjects do not exist.");
            }
        }

        return ToSubjectsDto(await _teacherSubjects.ReplaceAsync(tenantId, teacherId, wanted, cancellationToken));
    }

    private static TeacherSubjectsDto ToSubjectsDto(IReadOnlyList<TeacherSubjectRecord> subjects) =>
        new() { Subjects = subjects.Select(subject => subject.ToDto()).ToList() };
}
