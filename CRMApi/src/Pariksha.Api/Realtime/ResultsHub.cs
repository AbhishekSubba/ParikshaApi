using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Pariksha.Infrastructure.Auth;

namespace Pariksha.Api.Realtime;

/// <summary>
/// Tells a browser that the leaderboard of a test it is looking at has changed, so it reads it again. The hub carries no
/// scores: the numbers come from GET /tests/{id}/leaderboard, which decides what each person may see. A connection can
/// only join the groups of its own institute.
/// </summary>
[Authorize]
public sealed class ResultsHub : Hub
{
    public const string Route = "/hubs/results";

    /// <summary>The name of the message sent to the browsers. The payload is the test id.</summary>
    public const string LeaderboardChanged = "LeaderboardChanged";

    /// <summary>The group of the browsers watching one test of one institute.</summary>
    public static string GroupOf(Guid tenantId, Guid testId) => $"t:{tenantId:N}:{testId:N}";

    public async Task WatchTest(Guid testId)
    {
        if (TryGetTenantId(out var tenantId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, GroupOf(tenantId, testId), Context.ConnectionAborted);
        }
    }

    public async Task UnwatchTest(Guid testId)
    {
        if (TryGetTenantId(out var tenantId))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupOf(tenantId, testId), Context.ConnectionAborted);
        }
    }

    private bool TryGetTenantId(out Guid tenantId) =>
        Guid.TryParse(Context.User?.FindFirst(JwtTokenService.TenantIdClaim)?.Value, out tenantId);
}
