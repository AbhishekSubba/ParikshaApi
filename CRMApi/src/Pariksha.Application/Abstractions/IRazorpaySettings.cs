namespace Pariksha.Application.Abstractions;

/// <summary>
/// The platform's Razorpay keys. They come from configuration (dotnet user-secrets, an environment variable or a key vault), never from
/// the database. A value that is not set is an empty string.
/// </summary>
public interface IRazorpaySettings
{
    /// <summary>The public key id. Null credentials mean the id or its secret is not set.</summary>
    string KeyId { get; }

    RazorpayCredentials? Credentials { get; }

    string WebhookSecret { get; }

    /// <summary>Whether students can pay online: both keys are set and payments are not switched off.</summary>
    bool Enabled { get; }
}
