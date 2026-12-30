using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

public interface IGuestService
{
    /// <summary>Opens or renews the session of a browser that has not signed in. An unknown key is treated like no key: a new visitor.</summary>
    Task<Result<GuestSessionDto>> OpenAsync(GuestSessionRequest? request, ClientInfo client, CancellationToken cancellationToken);
}
