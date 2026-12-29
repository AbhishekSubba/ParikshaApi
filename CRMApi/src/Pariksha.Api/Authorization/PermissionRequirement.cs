using Microsoft.AspNetCore.Authorization;
using Pariksha.Domain.Identity;
using Pariksha.Infrastructure.Auth;

namespace Pariksha.Api.Authorization;

/// <summary>"The role in the token must hold this permission." The table is Domain's RolePermissions.</summary>
public sealed class PermissionRequirement : IAuthorizationRequirement
{
    public PermissionRequirement(string permission)
    {
        Permission = permission;
    }

    public string Permission { get; }
}

public sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var role = context.User.FindFirst(JwtTokenService.RoleClaim)?.Value;
        if (RolePermissions.Has(role, requirement.Permission))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
