using Microsoft.Extensions.Options;
using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Payments;

/// <summary>Reads the Razorpay keys from the Payments:Razorpay section. They are read once, so the API is restarted after a change.</summary>
public sealed class RazorpaySettings : IRazorpaySettings
{
    public RazorpaySettings(IOptions<PaymentsOptions> options)
    {
        var razorpay = options.Value.Razorpay;
        var secret = razorpay.KeySecret?.Trim() ?? string.Empty;
        KeyId = razorpay.KeyId?.Trim() ?? string.Empty;
        WebhookSecret = razorpay.WebhookSecret?.Trim() ?? string.Empty;
        Credentials = KeyId.Length > 0 && secret.Length > 0 ? new RazorpayCredentials(KeyId, secret) : null;
        Enabled = razorpay.Enabled && Credentials is not null;
    }

    public string KeyId { get; }

    public RazorpayCredentials? Credentials { get; }

    public string WebhookSecret { get; }

    public bool Enabled { get; }
}
