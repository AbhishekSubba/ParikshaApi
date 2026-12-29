using Microsoft.AspNetCore.SignalR;
using Pariksha.Application.Abstractions;

namespace Pariksha.Api.Realtime;

/// <summary>Sends "the leaderboard of this test changed" to the browsers that have it open.</summary>
public sealed class SignalRResultsNotifier : IResultsNotifier
{
    private readonly IHubContext<ResultsHub> _hub;

    public SignalRResultsNotifier(IHubContext<ResultsHub> hub)
    {
        _hub = hub;
    }

    public Task LeaderboardChangedAsync(Guid tenantId, Guid testId, CancellationToken cancellationToken) =>
        _hub.Clients.Group(ResultsHub.GroupOf(tenantId, testId)).SendAsync(ResultsHub.LeaderboardChanged, testId, cancellationToken);
}
