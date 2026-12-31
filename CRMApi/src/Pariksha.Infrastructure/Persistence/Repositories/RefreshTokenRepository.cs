using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly IDbExecutor _db;

    public RefreshTokenRepository(IDbExecutor db)
    {
        _db = db;
    }

    // Refresh runs before the institute is known, so every call here is a platform call.

    public Task InsertAsync(NewRefreshToken token, CancellationToken cancellationToken) =>
        _db.ExecuteAsync(
            DbScope.Platform,
            "sp_auth_insert_refresh_token",
            new
            {
                id = token.Id,
                userId = token.UserId,
                tenantId = token.TenantId,
                tokenHash = token.Hash,
                familyId = token.FamilyId,
                expiresAt = token.ExpiresAt,
                createdIp = token.IpAddress,
                userAgent = token.UserAgent,
            },
            cancellationToken);

    public async Task<RotationResult> RotateAsync(
        byte[] oldHash,
        Guid newTokenId,
        RefreshTokenIssue newToken,
        ClientInfo client,
        int reuseGraceSeconds,
        CancellationToken cancellationToken)
    {
        var row = await _db.QueryFirstOrDefaultAsync<RotationRow>(
            DbScope.Platform,
            "fn_auth_rotate_refresh_token",
            new
            {
                oldHash,
                newId = newTokenId,
                newHash = newToken.Hash,
                newExpiresAt = newToken.ExpiresAt,
                createdIp = client.IpAddress,
                userAgent = client.UserAgent,
                reuseGraceSeconds = reuseGraceSeconds,
            },
            cancellationToken);

        if (row is null)
        {
            return new RotationResult(RotationOutcome.NotFound, null, null, null);
        }

        return new RotationResult(ParseOutcome(row.Outcome), row.UserId, row.TenantId, row.FamilyId);
    }

    public Task RevokeFamilyAsync(byte[] tokenHash, string reason, CancellationToken cancellationToken) =>
        _db.ExecuteAsync(
            DbScope.Platform,
            "sp_auth_revoke_token_family",
            new { tokenHash, reason },
            cancellationToken);

    public Task RevokeUserTokensAsync(Guid userId, string reason, CancellationToken cancellationToken) =>
        _db.ExecuteAsync(
            DbScope.Platform,
            "sp_auth_revoke_user_tokens",
            new { userId, reason },
            cancellationToken);

    private static RotationOutcome ParseOutcome(string outcome) => outcome switch
    {
        "ok" => RotationOutcome.Ok,
        "expired" => RotationOutcome.Expired,
        "revoked" => RotationOutcome.Revoked,
        "recently_rotated" => RotationOutcome.RecentlyRotated,
        "reused" => RotationOutcome.Reused,
        _ => RotationOutcome.NotFound,
    };

    /// <summary>One row from fn_auth_rotate_refresh_token.</summary>
    private sealed class RotationRow
    {
        public string Outcome { get; init; } = string.Empty;
        public Guid? UserId { get; init; }
        public Guid? TenantId { get; init; }
        public Guid PlatformId { init => TenantId = value; }
        public Guid? FamilyId { get; init; }
    }
}
