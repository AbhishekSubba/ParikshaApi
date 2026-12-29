using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>An institute looking at itself.</summary>
public interface IInstituteService
{
    /// <summary>Branding for the login page, for the institute named by X-Tenant. No sign-in needed.</summary>
    Task<Result<PublicInstituteDto>> GetPublicAsync(CancellationToken cancellationToken);

    /// <summary>The signed-in person's own institute, with GST details.</summary>
    Task<Result<InstituteDto>> GetCurrentAsync(CancellationToken cancellationToken);

    Task<Result<InstituteDto>> UpdateCurrentAsync(UpdateInstituteRequest request, CancellationToken cancellationToken);
}
