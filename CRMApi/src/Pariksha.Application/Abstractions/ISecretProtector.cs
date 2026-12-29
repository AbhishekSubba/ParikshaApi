namespace Pariksha.Application.Abstractions;

/// <summary>
/// Keeps an institute's Razorpay secrets unreadable in the database. The key lives in configuration (an environment variable or a
/// user secret), never in the database next to what it protects. The version is stored with the secret so the key can be replaced
/// later without losing what was saved with the old one.
/// </summary>
public interface ISecretProtector
{
    /// <summary>The version of the key that <see cref="Protect"/> uses now.</summary>
    int CurrentVersion { get; }

    byte[] Protect(string plain);

    /// <summary>Reads a secret that was protected with the given key version. Throws when the bytes were changed or the key is wrong.</summary>
    string Unprotect(byte[] protectedBytes, int keyVersion);
}
