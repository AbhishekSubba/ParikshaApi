using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Jobs;

/// <summary>
/// Marks the subscriptions whose end date has passed as expired and adds what they paid to the year's earnings. Access
/// ends at the end date whether or not this has run, so a late run never gives anyone extra time.
/// </summary>
public sealed class SubscriptionExpiryJob
{
    private readonly ISubscriptionRepository _subscriptions;

    public SubscriptionExpiryJob(ISubscriptionRepository subscriptions)
    {
        _subscriptions = subscriptions;
    }

    public Task RunAsync(CancellationToken cancellationToken) => _subscriptions.ExpireAsync(cancellationToken);
}
