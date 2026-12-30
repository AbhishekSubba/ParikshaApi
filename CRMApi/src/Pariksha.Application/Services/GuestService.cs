using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Services;

/// <summary>
/// Visitors who try previous-year papers without signing in. The browser holds a random key and the database only its hash, the same as
/// for a refresh token. How many papers a visitor has used is counted by the database when a paper starts, so nothing the browser says
/// changes it. Clearing the browser's data does give a new visitor: "per browser" cannot be stricter than that.
/// </summary>
public sealed class GuestService : IGuestService
{
    /// <summary>A real key has 43 characters. Anything much longer is not one of ours.</summary>
    private const int MaxKeyLength = 100;

    private readonly IGuestRepository _guests;
    private readonly ITenantContext _platform;
    private readonly ITokenService _tokens;
    private readonly IClock _clock;

    public GuestService(IGuestRepository guests, ITenantContext platform, ITokenService tokens, IClock clock)
    {
        _guests = guests;
        _platform = platform;
        _tokens = tokens;
        _clock = clock;
    }

    public async Task<Result<GuestSessionDto>> OpenAsync(GuestSessionRequest? request, ClientInfo client, CancellationToken cancellationToken)
    {
        if (_platform.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var key = request?.Key?.Trim();
        var known = !string.IsNullOrEmpty(key) && key.Length <= MaxKeyLength;
        var fresh = _tokens.CreateRefreshToken();

        var guest = await _guests.OpenAsync(
            tenantId,
            known ? _tokens.HashRefreshToken(key!) : null,
            Guid.CreateVersion7(),
            fresh.Hash,
            client.IpAddress,
            _clock.UtcNow,
            cancellationToken);

        var access = _tokens.CreateAccessToken(new UserAccount
        {
            Id = guest.UserId,
            TenantId = tenantId,
            TenantSlug = _platform.Slug,
            Email = string.Empty,
            FullName = Roles.Guest,
            Role = Roles.Guest,
            Status = UserStatuses.Active,
        });

        return new GuestSessionDto
        {
            Key = guest.IsNew ? fresh.Token : key!,
            AccessToken = access.Token,
            AccessTokenExpiresAt = access.ExpiresAt,
            Used = guest.Used,
            Limit = guest.PaperLimit,
        };
    }
}
