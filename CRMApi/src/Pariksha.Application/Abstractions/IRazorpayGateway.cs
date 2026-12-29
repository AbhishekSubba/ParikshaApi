using Pariksha.Application.Common;

namespace Pariksha.Application.Abstractions;

/// <summary>An institute's own Razorpay keys. Money goes to the institute's account, never through ours.</summary>
public sealed record RazorpayCredentials(string KeyId, string KeySecret);

public sealed record RazorpayOrder(string Id, long AmountPaise, string Currency);

public sealed record RazorpayRefund(string Id);

/// <summary>The part of Razorpay we use. Behind an interface so tests never call the real service.</summary>
public interface IRazorpayGateway
{
    /// <summary>Opens an order. <paramref name="receipt"/> is our payment id, so a support person can match the two.</summary>
    Task<Result<RazorpayOrder>> CreateOrderAsync(
        RazorpayCredentials credentials,
        long amountPaise,
        string receipt,
        IReadOnlyDictionary<string, string> notes,
        CancellationToken cancellationToken);

    /// <summary>Gives a whole payment back.</summary>
    Task<Result<RazorpayRefund>> RefundAsync(
        RazorpayCredentials credentials,
        string razorpayPaymentId,
        long amountPaise,
        string reason,
        CancellationToken cancellationToken);

    /// <summary>Whether Razorpay accepts these keys. Used when the admin saves them.</summary>
    Task<Result> CheckCredentialsAsync(RazorpayCredentials credentials, CancellationToken cancellationToken);
}
