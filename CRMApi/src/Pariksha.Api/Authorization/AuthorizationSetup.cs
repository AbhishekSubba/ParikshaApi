using Microsoft.AspNetCore.Authorization;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Authorization;

public static class AuthorizationSetup
{
    /// <summary>One policy per permission, named like the permission: [Authorize(Policy = Permissions.ManageStaff)].</summary>
    public static IServiceCollection AddPermissionPolicies(this IServiceCollection services)
    {
        services.AddSingleton<IAuthorizationHandler, PermissionHandler>();

        services.AddAuthorization(options =>
        {
            foreach (var permission in Permissions.All)
            {
                options.AddPolicy(permission, policy => policy
                    .RequireAuthenticatedUser()
                    .AddRequirements(new PermissionRequirement(permission)));
            }
        });

        return services;
    }
}
