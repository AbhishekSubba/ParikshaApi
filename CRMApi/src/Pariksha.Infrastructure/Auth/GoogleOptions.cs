namespace Pariksha.Infrastructure.Auth;

/// <summary>Bound from the "Google" section.</summary>
public sealed class GoogleOptions
{
    public const string SectionName = "Google";

    /// <summary>
    /// The OAuth client id of the React app (from the Google Cloud console). The ID token's audience
    /// must be this value. It is public, but it still comes from configuration, not from code.
    /// </summary>
    public string ClientId { get; set; } = string.Empty;
}
