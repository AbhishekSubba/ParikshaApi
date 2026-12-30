using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.Http;
using Pariksha.Application.Common;
using Pariksha.Infrastructure.Auth;

namespace Pariksha.Api.RateLimiting;

public static class RateLimitPolicies
{
    /// <summary>Google sign-in, refresh and logout. Keyed by IP address.</summary>
    public const string Auth = "auth";

    /// <summary>Spreadsheet uploads. Checking a sheet is heavy, so each signed-in person gets 10 a minute.</summary>
    public const string Import = "import";

    /// <summary>The public catalogue (series list and pages). Keyed by IP address: 120 a minute.</summary>
    public const string Catalogue = "catalogue";

    /// <summary>Price quotes with a coupon code. Keyed by IP address: 15 a minute, so codes cannot be guessed in bulk.</summary>
    public const string Coupon = "coupon";

    /// <summary>
    /// Everything a student does around a test: the brief, start, the paper, saving answers, submitting. Each signed-in
    /// student gets 120 a minute. A test screen saves every few seconds, so real use is a quarter of that.
    /// </summary>
    public const string Attempt = "attempt";

    /// <summary>Opening a Razorpay checkout. Each order is a call to Razorpay, so each signed-in student gets 20 a minute.</summary>
    public const string Checkout = "checkout";

    /// <summary>Razorpay's webhook. Keyed by IP address: 600 a minute, far above real traffic, so a flood cannot reach the database.</summary>
    public const string Webhook = "webhook";

    /// <summary>Excel reports and PDF receipts. Building one reads a lot of rows, so each signed-in person gets 10 a minute.</summary>
    public const string Reports = "reports";

    /// <summary>
    /// Opening or renewing a visitor's session. Keyed by IP address: 60 a minute. Many phones can share one address, so it is generous,
    /// and it still stops a script from making visitors by the thousand.
    /// </summary>
    public const string Guest = "guest";

    public static IServiceCollection AddPariskhaRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, _) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await context.HttpContext.Response.WriteAsJsonAsync(new ApiError(
                    "RATE_LIMITED",
                    "Too many attempts. Please wait a minute and try again.",
                    null,
                    context.HttpContext.TraceIdentifier));
            };

            options.AddPolicy(Auth, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 20,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));

            options.AddPolicy(Guest, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 60,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));

            options.AddPolicy(Catalogue, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 120,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));

            options.AddPolicy(Coupon, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 15,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));

            options.AddPolicy(Attempt, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.User.FindFirst(JwtTokenService.SubjectClaim)?.Value
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 120,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));

            options.AddPolicy(Checkout, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.User.FindFirst(JwtTokenService.SubjectClaim)?.Value
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 20,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));

            options.AddPolicy(Webhook, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 600,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));

            options.AddPolicy(Reports, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.User.FindFirst(JwtTokenService.SubjectClaim)?.Value
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));

            options.AddPolicy(Import, httpContext => RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.User.FindFirst(JwtTokenService.SubjectClaim)?.Value
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));
        });

        return services;
    }
}
