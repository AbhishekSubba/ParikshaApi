using Microsoft.Extensions.Caching.Memory;
using Pariksha.Api.Http;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Middleware;

/// <summary>
/// An access token says what somebody was when it was made, up to 15 minutes ago. This asks the database what they are now, so that a person
/// who was removed, or whose role was changed, loses the old rights at once. The answer is a 401: the app then renews its session, which
/// gives the new role, or signs the person out. Staff are looked up on every request. Students and visitors are many and may do little, so
/// a matching answer is kept for a few seconds.
/// </summary>
public sealed class AccountCheckMiddleware
{
    private static readonly TimeSpan CacheTime = TimeSpan.FromSeconds(15);

    private readonly RequestDelegate _next;

    public AccountCheckMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, ICurrentUser currentUser, IAccountRepository accounts, IMemoryCache cache)
    {
        // Renewing and ending a session have to work with an old token. They check the account themselves.
        if (currentUser.UserId is { } userId && !context.Request.Path.StartsWithSegments("/api/v1/auth"))
        {
            var role = currentUser.Role;
            var key = $"account-role:{userId}";
            var mayCache = role is Roles.Student or Roles.Guest or Roles.Applicant;
            if (!mayCache || !cache.TryGetValue(key, out string? known) || known != role)
            {
                var account = await accounts.GetAsync(userId, context.RequestAborted);
                if (account is null || account.Role != role)
                {
                    await ApiErrors.WriteAsync(context, Errors.Unauthenticated);
                    return;
                }

                if (mayCache)
                {
                    cache.Set(key, role, CacheTime);
                }
            }
        }

        await _next(context);
    }
}
