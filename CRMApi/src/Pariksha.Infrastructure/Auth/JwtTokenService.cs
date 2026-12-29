using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Pariksha.Application.Abstractions;
using Pariksha.Domain.Identity;

namespace Pariksha.Infrastructure.Auth;

/// <summary>
/// Issues the access token (a signed JWT) and the refresh token (random bytes). Only the SHA-256 of a
/// refresh token is stored, so a copy of the database cannot be used to sign in.
/// </summary>
public sealed class JwtTokenService : ITokenService
{
    public const string SubjectClaim = "sub";
    public const string TenantIdClaim = "tenant_id";
    public const string TenantSlugClaim = "tenant_slug";
    public const string RoleClaim = "role";
    public const string NameClaim = "name";

    private readonly JwtOptions _options;
    private readonly IClock _clock;
    private readonly JsonWebTokenHandler _handler = new();
    private readonly SigningCredentials _credentials;

    public JwtTokenService(IOptions<JwtOptions> options, IClock clock)
    {
        _options = options.Value;
        _clock = clock;

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SigningKey));
        _credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public AccessTokenResult CreateAccessToken(UserAccount account)
    {
        var now = _clock.UtcNow;
        var expires = now.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(SubjectClaim, account.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, account.Email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(NameClaim, account.FullName),
            new(RoleClaim, account.Role),
        };

        if (account.TenantId is { } tenantId)
        {
            claims.Add(new Claim(TenantIdClaim, tenantId.ToString()));
            claims.Add(new Claim(TenantSlugClaim, account.TenantSlug ?? string.Empty));
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            NotBefore = now.UtcDateTime,
            IssuedAt = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = _credentials,
        };

        return new AccessTokenResult(_handler.CreateToken(descriptor), expires);
    }

    public RefreshTokenIssue CreateRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        var token = Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        var expires = _clock.UtcNow.AddDays(_options.RefreshTokenDays);

        return new RefreshTokenIssue(token, HashRefreshToken(token), expires);
    }

    public byte[] HashRefreshToken(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));
}
