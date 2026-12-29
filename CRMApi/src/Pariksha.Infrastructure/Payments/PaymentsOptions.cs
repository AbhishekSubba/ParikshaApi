namespace Pariksha.Infrastructure.Payments;

/// <summary>
/// Settings for online payments. Each institute has its own Razorpay keys, stored in the database encrypted. The key that encrypts
/// them is not in the database and not in code: it comes from an environment variable or a user secret.
/// </summary>
public sealed class PaymentsOptions
{
    public const string SectionName = "Payments";

    /// <summary>
    /// The encryption keys by version, each 32 random bytes written as base64. Set one with the environment variable
    /// Payments__Keys__1, or with dotnet user-secrets. To replace a key, add version 2, set CurrentKeyVersion to 2, and keep version 1
    /// until every institute has saved its keys again.
    /// </summary>
    public Dictionary<string, string> Keys { get; set; } = new();

    public int CurrentKeyVersion { get; set; } = 1;

    /// <summary>The address of this API on the internet, for the webhook address an institute pastes into Razorpay. No slash at the end.</summary>
    public string PublicApiUrl { get; set; } = string.Empty;

    /// <summary>Razorpay's API. Changed only in tests.</summary>
    public string RazorpayApiUrl { get; set; } = "https://api.razorpay.com/v1/";
}
