using Pariksha.Domain.Crm;

namespace Pariksha.Application.Abstractions;

/// <summary>An online payment that is waiting for the student to pay. The Razorpay order already exists.</summary>
public sealed record NewOnlinePayment(
    Guid Id,
    Guid StudentId,
    string Kind,
    Guid? SeriesId,
    Guid? CouponId,
    decimal ListPrice,
    decimal Discount,
    decimal Amount,
    string OrderId,
    Guid? ExamPlanId = null);

public interface IPaymentRepository
{
    /// <summary>ok, series_not_found, exam_plan_not_found, plan_not_found or exceeds_balance.</summary>
    Task<string> CreateAsync(Guid tenantId, NewOnlinePayment payment, CancellationToken cancellationToken);

    /// <summary>Found by its id, its Razorpay order or its Razorpay payment. Null when none matches.</summary>
    Task<PaymentLookupRecord?> FindAsync(Guid tenantId, Guid? id, string? orderId, string? razorpayPaymentId, CancellationToken cancellationToken);

    /// <summary>
    /// The money arrived: gives the student what they paid for and issues the receipt, in one transaction. Safe to call again from the
    /// browser and from the webhook: the second call changes nothing. Codes: ok, not_found, refunded.
    /// </summary>
    Task<PaymentPaidRecord> MarkPaidAsync(Guid tenantId, Guid paymentId, string? razorpayPaymentId, string? method, DateTimeOffset paidAt, CancellationToken cancellationToken);

    /// <summary>Only a payment that is still waiting becomes failed. Returns whether it changed.</summary>
    Task<bool> MarkFailedAsync(Guid tenantId, Guid paymentId, string? reason, CancellationToken cancellationToken);

    /// <summary>Gives a whole payment back in the books: a credit note, and the series or the instalments are taken back.</summary>
    Task<RefundRecord> RefundAsync(Guid tenantId, Guid paymentId, Guid actorId, string? reason, string? razorpayRefundId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PaymentHistoryRecord>> ListMineAsync(Guid tenantId, Guid studentId, CancellationToken cancellationToken);

    /// <summary>Orders nobody paid within a day become abandoned, for every institute. Returns how many.</summary>
    Task<int> AbandonStaleAsync(CancellationToken cancellationToken);

    // Webhook events

    /// <summary>True when this call should handle the event: it is new, or an earlier attempt failed and was released.</summary>
    Task<bool> ClaimEventAsync(Guid tenantId, string eventId, string eventName, CancellationToken cancellationToken);

    Task FinishEventAsync(Guid tenantId, string eventId, string outcome, CancellationToken cancellationToken);

    /// <summary>Lets Razorpay's next retry of the event be handled again.</summary>
    Task ReleaseEventAsync(Guid tenantId, string eventId, CancellationToken cancellationToken);

    // Keys

    Task<PaymentSettingsRecord?> GetSettingsAsync(Guid tenantId, CancellationToken cancellationToken);

    /// <summary>A null secret keeps the stored one. False when nothing is stored yet and a secret is missing.</summary>
    Task<bool> SaveSettingsAsync(
        Guid tenantId,
        Guid actorId,
        string keyId,
        byte[]? keySecretEnc,
        byte[]? webhookSecretEnc,
        int keyVersion,
        bool isLive,
        bool enabled,
        CancellationToken cancellationToken);
}
