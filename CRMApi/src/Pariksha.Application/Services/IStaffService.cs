using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

public interface IStaffService
{
    Task<Result<IReadOnlyList<StaffMemberDto>>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Lets a person sign in with their Google account, with a role.</summary>
    Task<Result<StaffMemberDto>> InviteAsync(InviteStaffRequest request, CancellationToken cancellationToken);

    /// <summary>Changes a person's role and area. Takes effect the next time they sign in.</summary>
    Task<Result<StaffMemberDto>> UpdateAsync(Guid id, UpdateStaffRequest request, CancellationToken cancellationToken);

    /// <summary>Takes away a person's access.</summary>
    Task<Result> RemoveAsync(Guid id, CancellationToken cancellationToken);
}
