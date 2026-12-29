using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>What a student does about money: pays online with the institute's Razorpay account, and looks at what they paid.</summary>
public interface IPaymentService
{
    /// <summary>Opens a Razorpay order for a test series or for the course fee, and keeps a payment that waits for the money.</summary>
    Task<Result<CheckoutDto>> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// The student's browser says the payment went through. The signature is checked with the institute's secret, and only then does the
    /// student get what they paid for.
    /// </summary>
    Task<Result<PaymentResultDto>> VerifyAsync(VerifyPaymentRequest request, CancellationToken cancellationToken);

    /// <summary>The window was closed or the payment failed. A later success for the same order still counts.</summary>
    Task<Result> ReportFailureAsync(PaymentFailedRequest request, CancellationToken cancellationToken);

    /// <summary>The student's own payment history, newest first.</summary>
    Task<Result<IReadOnlyList<PaymentDto>>> ListMineAsync(CancellationToken cancellationToken);

    /// <summary>One of the student's own receipts.</summary>
    Task<Result<ReceiptDto>> GetMyReceiptAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Razorpay tells us about a payment. It arrives without a sign-in, so the signature is the proof. This is what gives the student
    /// their series when they paid and then closed the browser. Handling the same event twice changes nothing.
    /// </summary>
    Task<Result> HandleWebhookAsync(string tenantSlug, string body, string? signature, string? eventId, CancellationToken cancellationToken);
}
