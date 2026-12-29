using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>Platform work for the SuperAdmin: all institutes.</summary>
public interface ITenantService
{
    Task<Result<PagedResult<InstituteDto>>> ListAsync(string? search, string? status, int page, int pageSize, CancellationToken cancellationToken);

    Task<Result<InstituteDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Creates an institute and invites its first admin by Google email.</summary>
    Task<Result<InstituteDto>> CreateAsync(CreateTenantRequest request, CancellationToken cancellationToken);

    Task<Result<InstituteDto>> UpdateAsync(Guid id, UpdateTenantRequest request, CancellationToken cancellationToken);
}
