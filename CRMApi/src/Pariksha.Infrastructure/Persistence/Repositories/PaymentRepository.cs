using Pariksha.Application.Abstractions;
using Pariksha.Domain.Crm;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class PaymentRepository : IPaymentRepository
{
    private readonly IDbExecutor _db;

    public PaymentRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<string> CreateAsync(Guid tenantId, NewOnlinePayment payment, CancellationToken cancellationToken) =>
        _db.ScalarAsync<string>(
            DbScope.ForTenant(tenantId),
            "fn_payments_create",
            new
            {
                tenantId,
                id = payment.Id,
                studentId = payment.StudentId,
                kind = payment.Kind,
                seriesId = payment.SeriesId,
                couponId = payment.CouponId,
                listPrice = payment.ListPrice,
                discount = payment.Discount,
                amount = payment.Amount,
                orderId = payment.OrderId,
                examPlanId = payment.ExamPlanId,
            },
            cancellationToken);

    public Task<PaymentLookupRecord?> FindAsync(Guid tenantId, Guid? id, string? orderId, string? razorpayPaymentId, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<PaymentLookupRecord>(
            DbScope.ForTenant(tenantId),
            "fn_payments_find",
            new { tenantId, id, orderId, razorpayPaymentId },
            cancellationToken);

    public async Task<PaymentPaidRecord> MarkPaidAsync(Guid tenantId, Guid paymentId, string? razorpayPaymentId, string? method, DateTimeOffset paidAt, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<PaymentPaidRecord>(
            DbScope.ForTenant(tenantId),
            "fn_payments_mark_paid",
            new { tenantId, paymentId, razorpayPaymentId, method, paidAt },
            cancellationToken) ?? throw new InvalidOperationException("fn_payments_mark_paid returned no row.");

    public Task<bool> MarkFailedAsync(Guid tenantId, Guid paymentId, string? reason, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(
            DbScope.ForTenant(tenantId),
            "fn_payments_mark_failed",
            new { tenantId, paymentId, reason },
            cancellationToken);

    public async Task<RefundRecord> RefundAsync(Guid tenantId, Guid paymentId, Guid actorId, string? reason, string? razorpayRefundId, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<RefundRecord>(
            DbScope.ForTenant(tenantId),
            "fn_payments_refund",
            new { tenantId, paymentId, actorId, reason, razorpayRefundId },
            cancellationToken) ?? throw new InvalidOperationException("fn_payments_refund returned no row.");

    public Task<IReadOnlyList<PaymentHistoryRecord>> ListMineAsync(Guid tenantId, Guid studentId, CancellationToken cancellationToken) =>
        _db.QueryAsync<PaymentHistoryRecord>(
            DbScope.ForTenant(tenantId),
            "fn_payments_mine",
            new { tenantId, studentId },
            cancellationToken);

    public Task<int> AbandonStaleAsync(CancellationToken cancellationToken) =>
        _db.ScalarAsync<int>(DbScope.Platform, "fn_payments_abandon_stale", null, cancellationToken);

    // ------------------------------------------------------------------ Webhook events

    public Task<bool> ClaimEventAsync(Guid tenantId, string eventId, string eventName, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(
            DbScope.ForTenant(tenantId),
            "fn_razorpay_events_claim",
            new { tenantId, eventId, @event = eventName },
            cancellationToken);

    public Task FinishEventAsync(Guid tenantId, string eventId, string outcome, CancellationToken cancellationToken) =>
        _db.ExecuteAsync(
            DbScope.ForTenant(tenantId),
            "fn_razorpay_events_finish",
            new { tenantId, eventId, outcome },
            cancellationToken);

    public Task ReleaseEventAsync(Guid tenantId, string eventId, CancellationToken cancellationToken) =>
        _db.ExecuteAsync(
            DbScope.ForTenant(tenantId),
            "fn_razorpay_events_release",
            new { tenantId, eventId },
            cancellationToken);

    // ------------------------------------------------------------------ The institute's keys

    public Task<PaymentSettingsRecord?> GetSettingsAsync(Guid tenantId, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<PaymentSettingsRecord>(
            DbScope.ForTenant(tenantId),
            "fn_payment_settings_get",
            new { tenantId },
            cancellationToken);

    public Task<bool> SaveSettingsAsync(
        Guid tenantId,
        Guid actorId,
        string keyId,
        byte[]? keySecretEnc,
        byte[]? webhookSecretEnc,
        int keyVersion,
        bool isLive,
        bool enabled,
        CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(
            DbScope.ForTenant(tenantId),
            "fn_payment_settings_save",
            new { tenantId, actorId, keyId, keySecretEnc, webhookSecretEnc, keyVersion, isLive, enabled },
            cancellationToken);
}
