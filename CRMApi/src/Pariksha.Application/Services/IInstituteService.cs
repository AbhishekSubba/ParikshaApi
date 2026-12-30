using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>The platform's own details, as printed on receipts.</summary>
public interface IInstituteService
{
    Task<Result<InstituteDto>> GetCurrentAsync(CancellationToken cancellationToken);

    Task<Result<InstituteDto>> UpdateCurrentAsync(UpdateInstituteRequest request, CancellationToken cancellationToken);
}
