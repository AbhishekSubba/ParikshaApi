using Pariksha.Application.Common;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Abstractions;

public sealed record NewStaff(Guid Id, string Email, string EmailKey, string FullName, string Role, string Area);

public interface IStaffRepository
{
    Task<IReadOnlyList<StaffMember>> ListAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<StaffMember?> GetAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>Fails with a validation error when the email is already used anywhere on the platform.</summary>
    Task<Result<StaffMember>> CreateAsync(Guid tenantId, NewStaff staff, CancellationToken cancellationToken);

    /// <summary>Fails with STAFF_NOT_FOUND or LAST_ADMIN.</summary>
    Task<Result<StaffMember>> UpdateAsync(Guid tenantId, Guid id, string role, string area, CancellationToken cancellationToken);

    /// <summary>Fails with STAFF_NOT_FOUND or LAST_ADMIN. Also revokes the person's refresh tokens.</summary>
    Task<Result> RemoveAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);
}
