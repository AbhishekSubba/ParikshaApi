using Pariksha.Application.Common;

namespace Pariksha.Application.Abstractions;

public sealed record NewRefreshToken(
    Guid Id,
    Guid UserId,
    Guid? TenantId,
    byte[] Hash,
    Guid FamilyId,
    DateTimeOffset ExpiresAt,
    string? IpAddress,
    string? UserAgent);

public enum RotationOutcome
{
    Ok,
    NotFound,
    Expired,
    Revoked,

    /// <summary>The token was used a moment ago, for example two tabs refreshing together. Refused, the family is kept.</summary>
    RecentlyRotated,

    /// <summary>The token was used long ago and is being replayed. The whole family has been revoked.</summary>
    Reused,
}

public sealed record RotationResult(RotationOutcome Outcome, Guid? UserId, Guid? TenantId, Guid? FamilyId);

public interface IRefreshTokenRepository
{
    Task InsertAsync(NewRefreshToken token, CancellationToken cancellationToken);

    /// <summary>Swaps an old token for a new one in one atomic step. See fn_auth_rotate_refresh_token.</summary>
    Task<RotationResult> RotateAsync(
        byte[] oldHash,
        Guid newTokenId,
        RefreshTokenIssue newToken,
        ClientInfo client,
        int reuseGraceSeconds,
        CancellationToken cancellationToken);

    Task RevokeFamilyAsync(byte[] tokenHash, string reason, CancellationToken cancellationToken);

    Task RevokeUserTokensAsync(Guid userId, string reason, CancellationToken cancellationToken);
}
