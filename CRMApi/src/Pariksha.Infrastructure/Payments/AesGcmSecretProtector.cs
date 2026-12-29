using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Payments;

/// <summary>
/// AES-256-GCM. A stored secret is: a random 12-byte nonce, a 16-byte tag, then the encrypted text. The tag makes any change to the
/// bytes (or a wrong key) fail when the secret is read, instead of returning wrong text. The key version is stored beside the secret
/// by the database, not inside it.
/// </summary>
public sealed class AesGcmSecretProtector : ISecretProtector
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int KeySize = 32;

    // Binds the encrypted bytes to this use: a value copied from another column of the database does not decrypt here.
    private static readonly byte[] AssociatedData = Encoding.UTF8.GetBytes("pariksha.razorpay.v1");

    private readonly IOptions<PaymentsOptions> _options;

    public AesGcmSecretProtector(IOptions<PaymentsOptions> options)
    {
        _options = options;
    }

    public int CurrentVersion => _options.Value.CurrentKeyVersion;

    public byte[] Protect(string plain)
    {
        ArgumentException.ThrowIfNullOrEmpty(plain);

        var key = KeyFor(CurrentVersion);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var plainBytes = Encoding.UTF8.GetBytes(plain);
        var cipher = new byte[plainBytes.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plainBytes, cipher, tag, AssociatedData);

        var result = new byte[NonceSize + TagSize + cipher.Length];
        nonce.CopyTo(result, 0);
        tag.CopyTo(result, NonceSize);
        cipher.CopyTo(result, NonceSize + TagSize);
        return result;
    }

    public string Unprotect(byte[] protectedBytes, int keyVersion)
    {
        ArgumentNullException.ThrowIfNull(protectedBytes);
        if (protectedBytes.Length < NonceSize + TagSize)
        {
            throw new CryptographicException("The stored secret is too short to be valid.");
        }

        var key = KeyFor(keyVersion);
        var nonce = protectedBytes.AsSpan(0, NonceSize);
        var tag = protectedBytes.AsSpan(NonceSize, TagSize);
        var cipher = protectedBytes.AsSpan(NonceSize + TagSize);
        var plain = new byte[cipher.Length];

        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain, AssociatedData);
        return Encoding.UTF8.GetString(plain);
    }

    private byte[] KeyFor(int version)
    {
        if (!_options.Value.Keys.TryGetValue(version.ToString(System.Globalization.CultureInfo.InvariantCulture), out var text) || string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException(
                $"Payments:Keys:{version} is not set. Make a key with: openssl rand -base64 32. Then set it with the environment variable Payments__Keys__{version} or with dotnet user-secrets.");
        }

        byte[] key;
        try
        {
            key = Convert.FromBase64String(text.Trim());
        }
        catch (FormatException)
        {
            throw new InvalidOperationException($"Payments:Keys:{version} is not base64. Make a key with: openssl rand -base64 32.");
        }

        if (key.Length != KeySize)
        {
            throw new InvalidOperationException($"Payments:Keys:{version} must be 32 bytes (44 characters of base64). Make a key with: openssl rand -base64 32.");
        }

        return key;
    }
}
