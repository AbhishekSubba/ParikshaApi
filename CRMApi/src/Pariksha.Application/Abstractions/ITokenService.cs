using Pariksha.Domain.Identity;

namespace Pariksha.Application.Abstractions;

public sealed record AccessTokenResult(string Token, DateTimeOffset ExpiresAt);

/// <summary>A new refresh token. Token goes to the client once. Hash is what the database keeps.</summary>
public sealed record RefreshTokenIssue(string Token, byte[] Hash, DateTimeOffset ExpiresAt);

public interface ITokenService
{
    AccessTokenResult CreateAccessToken(UserAccount account);

    RefreshTokenIssue CreateRefreshToken();

    byte[] HashRefreshToken(string token);
}
