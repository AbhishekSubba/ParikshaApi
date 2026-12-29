using Pariksha.Application.Abstractions;

namespace Pariksha.Application.Services;

internal static class ActorNames
{
    /// <summary>The name written next to an action on a timeline. The access token carries the id only.</summary>
    public static async Task<string> GetAsync(IAccountRepository accounts, Guid userId, CancellationToken cancellationToken)
    {
        var account = await accounts.GetAsync(userId, cancellationToken);
        return string.IsNullOrWhiteSpace(account?.FullName) ? "Staff" : account.FullName;
    }
}
