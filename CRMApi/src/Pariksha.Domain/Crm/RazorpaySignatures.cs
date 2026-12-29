using System.Security.Cryptography;
using System.Text;

namespace Pariksha.Domain.Crm;

/// <summary>
/// How we know a message really came from Razorpay. Both checks are HMAC-SHA256 in lower-case hex, compared in constant time.
///   Checkout: the signature of "order_id|payment_id", made with the institute's key secret.
///   Webhook: the signature of the raw request body, made with the webhook secret the admin typed into Razorpay's dashboard.
/// </summary>
public static class RazorpaySignatures
{
    public static string Sign(string message, string secret)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(message));
        return Convert.ToHexStringLower(hash);
    }

    public static bool VerifyCheckout(string orderId, string paymentId, string? signature, string keySecret) =>
        Matches(Sign($"{orderId}|{paymentId}", keySecret), signature);

    public static bool VerifyWebhook(string body, string? signature, string webhookSecret) =>
        Matches(Sign(body, webhookSecret), signature);

    private static bool Matches(string expected, string? given)
    {
        if (string.IsNullOrEmpty(given))
        {
            return false;
        }

        var left = Encoding.ASCII.GetBytes(expected);
        var right = Encoding.ASCII.GetBytes(given.Trim().ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(left, right);
    }
}
