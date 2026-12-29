using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Pariksha.Api.Http;
using Pariksha.Application.Common;
using Pariksha.Infrastructure.Auth;

namespace Pariksha.Api.Authorization;

public static class JwtBearerSetup
{
    private const string HubPathPrefix = "/hubs";

    public static IServiceCollection AddPariskhaAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // The options are filled from JwtOptions after configuration is final, so tests and
        // environment variables can change the key.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;

                // Keep claim names as they are in the token: sub, role, tenant_id.
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = JwtTokenService.NameClaim,
                    RoleClaimType = JwtTokenService.RoleClaim,
                };

                bearer.Events = new JwtBearerEvents
                {
                    // A browser cannot set the Authorization header on a WebSocket, so the live-leaderboard connection
                    // sends the token as ?access_token=. Only paths under /hubs accept it, never the REST endpoints.
                    OnMessageReceived = context =>
                    {
                        var token = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments(HubPathPrefix))
                        {
                            context.Token = token;
                        }

                        return Task.CompletedTask;
                    },
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        await ApiErrors.WriteAsync(context.HttpContext, Errors.Unauthenticated);
                    },
                    OnForbidden = context => ApiErrors.WriteAsync(context.HttpContext, Errors.Forbidden),
                };
            });

        return services;
    }
}
