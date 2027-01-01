namespace Pariksha.Infrastructure.Payments;

/// <summary>Settings for online payments.</summary>
public sealed class PaymentsOptions
{
    public const string SectionName = "Payments";

    public RazorpayOptions Razorpay { get; set; } = new();

    /// <summary>The address of this API on the internet, for the webhook address the Admin pastes into Razorpay. No slash at the end.</summary>
    public string PublicApiUrl { get; set; } = string.Empty;

    /// <summary>Razorpay's API. Changed only in tests.</summary>
    public string RazorpayApiUrl { get; set; } = "https://api.razorpay.com/v1/";
}

/// <summary>
/// The Razorpay keys. Secrets: set them with dotnet user-secrets (Payments:Razorpay:KeyId) or an environment variable
/// (Payments__Razorpay__KeyId), never in appsettings.json.
/// </summary>
public sealed class RazorpayOptions
{
    /// <summary>Starts with rzp_test_ or rzp_live_.</summary>
    public string KeyId { get; set; } = string.Empty;

    public string KeySecret { get; set; } = string.Empty;

    /// <summary>The same text as in Razorpay's webhook settings. Without it every webhook is refused.</summary>
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>False stops new online payments. Payments already made can still be confirmed and refunded.</summary>
    public bool Enabled { get; set; } = true;
}
