using Pariksha.Application.Abstractions;
using Pariksha.Domain.Catalog;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class SubscriptionRepository : ISubscriptionRepository
{
    private readonly IDbExecutor _db;

    public SubscriptionRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<IReadOnlyList<StudentLookup>> FindStudentsByEmailAsync(Guid tenantId, IReadOnlyCollection<string> emailKeys, CancellationToken cancellationToken) =>
        _db.QueryAsync<StudentLookup>(
            DbScope.ForTenant(tenantId),
            "fn_students_find_by_emails",
            new { tenantId, emailKeys = emailKeys.ToArray() },
            cancellationToken);

    public Task<SubscriptionGrant?> GrantAsync(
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
        CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<SubscriptionGrant>(
            DbScope.ForTenant(tenantId),
            "fn_subscriptions_grant",
            new { tenantId, actorId, studentId, seriesId, source, paymentId, couponId, amountPaid, validFrom, validUntil },
            cancellationToken);

    public Task<bool> RevokeAsync(Guid tenantId, Guid studentId, Guid seriesId, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(
            DbScope.ForTenant(tenantId),
            "fn_subscriptions_revoke",
            new { tenantId, studentId, seriesId },
            cancellationToken);

    public Task ExpireAsync(CancellationToken cancellationToken) =>
        _db.ExecuteAsync(DbScope.Platform, "sp_subscriptions_expire", null, cancellationToken);
}
