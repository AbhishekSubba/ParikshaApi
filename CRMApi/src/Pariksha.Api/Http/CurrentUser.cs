using System.Security.Claims;
using Pariksha.Application.Abstractions;
using Pariksha.Infrastructure.Auth;

namespace Pariksha.Api.Http;

/// <summary>The signed-in person, read from the claims of the validated access token.</summary>
public sealed class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public CurrentUser(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    private ClaimsPrincipal? Principal => _accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId => ReadGuid(JwtTokenService.SubjectClaim);

    public Guid? TenantId => ReadGuid(JwtTokenService.TenantIdClaim);

    public string? Role => Principal?.FindFirst(JwtTokenService.RoleClaim)?.Value;

    private Guid? ReadGuid(string claimType) =>
        Guid.TryParse(Principal?.FindFirst(claimType)?.Value, out var value) ? value : null;
}
