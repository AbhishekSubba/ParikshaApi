using Pariksha.Domain.Catalog;

namespace Pariksha.Application.Abstractions;

public interface ISubscriptionRepository
{
    /// <summary>The students of the institute among these normalised emails. An email that is not a student is left out.</summary>
    Task<IReadOnlyList<StudentLookup>> FindStudentsByEmailAsync(Guid tenantId, IReadOnlyCollection<string> emailKeys, CancellationToken cancellationToken);

    /// <summary>
    /// Gives a student a series until a date. A student who already has it keeps the later end date. Null when the
    /// student or the series is not found.
    /// </summary>
    Task<SubscriptionGrant?> GrantAsync(
        Guid tenantId,
        Guid actorId,
        Guid studentId,
        Guid seriesId,
        string source,
        Guid? paymentId,
        Guid? couponId,
        decimal amountPaid,
        DateTimeOffset validFrom,
        DateTimeOffset validUntil,
        CancellationToken cancellationToken);

    /// <summary>Takes a series away from a student. Returns false when they did not have it.</summary>
    Task<bool> RevokeAsync(Guid tenantId, Guid studentId, Guid seriesId, CancellationToken cancellationToken);

    /// <summary>Marks the subscriptions whose end date has passed as expired, for every institute.</summary>
    Task ExpireAsync(CancellationToken cancellationToken);
}
