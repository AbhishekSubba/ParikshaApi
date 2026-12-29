using Pariksha.Domain.Crm;

namespace Pariksha.Domain.Messaging;

/// <summary>
/// How we know a delivery report really came from the WhatsApp provider (or the relay in front of it): HMAC-SHA256 of the raw request
/// body with the platform's shared secret, in lower-case hex, compared in constant time. The same scheme as Razorpay's webhook, so the one
/// tested implementation is used for both.
/// </summary>
public static class WhatsAppSignatures
{
    /// <summary>The request header that carries the signature.</summary>
    public const string HeaderName = "X-Pariksha-Signature";

    public static string Sign(string body, string secret) => RazorpaySignatures.Sign(body, secret);

    public static bool Verify(string body, string? signature, string secret) =>
        !string.IsNullOrEmpty(secret) && RazorpaySignatures.VerifyWebhook(body, signature, secret);
}
