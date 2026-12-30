using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Services;

public sealed class StaffService : IStaffService
{
    private readonly IStaffRepository _staff;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<InviteStaffRequest> _inviteValidator;
    private readonly IValidator<UpdateStaffRequest> _updateValidator;

    public StaffService(
        IStaffRepository staff,
        ICurrentUser currentUser,
        IValidator<InviteStaffRequest> inviteValidator,
        IValidator<UpdateStaffRequest> updateValidator)
    {
        _staff = staff;
        _currentUser = currentUser;
        _inviteValidator = inviteValidator;
        _updateValidator = updateValidator;
    }

    private bool IsSuperAdmin => _currentUser.Role == Roles.SuperAdmin;

    public async Task<Result<IReadOnlyList<StaffMemberDto>>> ListAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var people = await _staff.ListAsync(tenantId, cancellationToken);
        IReadOnlyList<StaffMemberDto> dtos = people.Select(person => person.ToDto(_currentUser.UserId)).ToList();
        return Result<IReadOnlyList<StaffMemberDto>>.Success(dtos);
    }

    public async Task<Result<StaffMemberDto>> InviteAsync(InviteStaffRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var invalid = await _inviteValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        // The validator already proved these two work.
        EmailNormalizer.TryNormalize(request.Email, out var email, out var emailKey);
        ClientRoles.TryToStaffRole(request.Role, out var role);
        if (role == Roles.Admin && !IsSuperAdmin)
        {
            return Errors.OnlySuperAdmin;
        }

        var created = await _staff.CreateAsync(
            tenantId,
            new NewStaff(Guid.CreateVersion7(), email, emailKey, request.Name.Trim(), role, request.Area.Trim()),
            cancellationToken);

        return created.IsSuccess ? created.Value.ToDto(_currentUser.UserId) : created.Error;
    }

    public async Task<Result<StaffMemberDto>> UpdateAsync(Guid id, UpdateStaffRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var invalid = await _updateValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        ClientRoles.TryToStaffRole(request.Role, out var role);

        var existing = await _staff.GetAsync(tenantId, id, cancellationToken);
        if (existing is null)
        {
            return Errors.StaffNotFound;
        }

        // Changing your own area is fine. Changing your own role could lock you out.
        if (existing.Id == _currentUser.UserId && existing.Role != role)
        {
            return Errors.CannotChangeOwnRole;
        }

        // Making someone an Admin, or changing one, is for the SuperAdmin. An Admin may still change their own area.
        if ((existing.Role == Roles.Admin || role == Roles.Admin) && !IsSuperAdmin && existing.Id != _currentUser.UserId)
        {
            return Errors.OnlySuperAdmin;
        }

        var updated = await _staff.UpdateAsync(tenantId, id, role, request.Area.Trim(), IsSuperAdmin, cancellationToken);
        return updated.IsSuccess ? updated.Value.ToDto(_currentUser.UserId) : updated.Error;
    }

    public async Task<Result> RemoveAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        if (id == _currentUser.UserId)
        {
            return Errors.CannotRemoveSelf;
        }

        if (!IsSuperAdmin)
        {
            var existing = await _staff.GetAsync(tenantId, id, cancellationToken);
            if (existing is { Role: Roles.Admin })
            {
                return Errors.OnlySuperAdmin;
            }
        }

        return await _staff.RemoveAsync(tenantId, id, IsSuperAdmin, cancellationToken);
    }
}
