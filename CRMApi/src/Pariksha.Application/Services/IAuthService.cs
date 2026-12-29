using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

public interface IAuthService
{
    /// <summary>Signs a pre-registered person in with a Google ID token.</summary>
    /// <param name="requestedTenantSlug">The X-Tenant header, when the client sent one.</param>
    Task<Result<SessionDto>> SignInWithGoogleAsync(GoogleSignInRequest request, string? requestedTenantSlug, ClientInfo client, CancellationToken cancellationToken);

    /// <summary>Swaps a refresh token for a new access token and a new refresh token.</summary>
    Task<Result<SessionDto>> RefreshAsync(RefreshTokenRequest request, ClientInfo client, CancellationToken cancellationToken);

    /// <summary>Ends the session that the refresh token belongs to. Always succeeds.</summary>
    Task<Result> LogoutAsync(RefreshTokenRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Development only: signs in by email with no Google check. The API maps this route only when the
    /// environment is Development and Auth:EnableDevLogin is true. It never binds a Google subject.
    /// </summary>
    Task<Result<SessionDto>> SignInForDevelopmentAsync(string email, ClientInfo client, CancellationToken cancellationToken);

    /// <summary>The signed-in person, fresh from the database.</summary>
    Task<Result<UserDto>> GetCurrentUserAsync(CancellationToken cancellationToken);
}
