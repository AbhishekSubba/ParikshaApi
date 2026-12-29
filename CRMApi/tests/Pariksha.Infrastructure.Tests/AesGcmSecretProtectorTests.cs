using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Pariksha.Infrastructure.Payments;

namespace Pariksha.Infrastructure.Tests;

public sealed class AesGcmSecretProtectorTests
{
    private static string KeyText(byte seed) => Convert.ToBase64String(Enumerable.Range(0, 32).Select(i => (byte)(seed + i)).ToArray());

    private static AesGcmSecretProtector Protector(int current = 1, params (int Version, string Key)[] keys)
    {
        var options = new PaymentsOptions { CurrentKeyVersion = current };
        foreach (var (version, key) in keys)
        {
            options.Keys[version.ToString()] = key;
        }

        return new AesGcmSecretProtector(Options.Create(options));
    }

    private static AesGcmSecretProtector WithOneKey() => Protector(1, (1, KeyText(1)));

    [Fact]
    public void A_secret_comes_back_as_it_went_in()
    {
        var protector = WithOneKey();

        var locked = protector.Protect("rzp-secret-ü-123");

        Assert.Equal("rzp-secret-ü-123", protector.Unprotect(locked, 1));
    }

    [Fact]
    public void The_stored_bytes_do_not_contain_the_secret()
    {
        var locked = WithOneKey().Protect("plain-secret-value");

        var asText = System.Text.Encoding.UTF8.GetString(locked);
        Assert.DoesNotContain("plain-secret-value", asText);
    }

    [Fact]
    public void Locking_the_same_secret_twice_gives_different_bytes_because_each_lock_has_its_own_nonce()
    {
        var protector = WithOneKey();

        var first = protector.Protect("same-secret");
        var second = protector.Protect("same-secret");

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void The_bytes_are_a_nonce_a_tag_and_the_cipher()
    {
        var locked = WithOneKey().Protect("abcdef");

        Assert.Equal(12 + 16 + 6, locked.Length);
    }

    [Fact]
    public void A_changed_byte_is_noticed()
    {
        var protector = WithOneKey();
        var locked = protector.Protect("plain-secret-value");
        locked[^1] ^= 0x01;

        Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(locked, 1));
    }

    [Fact]
    public void A_changed_tag_is_noticed()
    {
        var protector = WithOneKey();
        var locked = protector.Protect("plain-secret-value");
        locked[12] ^= 0x01;

        Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(locked, 1));
    }

    [Fact]
    public void A_secret_does_not_open_with_another_key()
    {
        var locked = Protector(1, (1, KeyText(1))).Protect("plain-secret-value");
        var other = Protector(1, (1, KeyText(77)));

        Assert.ThrowsAny<CryptographicException>(() => other.Unprotect(locked, 1));
    }

    [Fact]
    public void Bytes_that_are_too_short_are_refused()
    {
        Assert.Throws<CryptographicException>(() => WithOneKey().Unprotect(new byte[10], 1));
    }

    [Fact]
    public void An_old_secret_still_opens_after_the_current_key_moves_on()
    {
        var oldKey = KeyText(1);
        var newKey = KeyText(40);
        var lockedWithOld = Protector(1, (1, oldKey), (2, newKey)).Protect("old-secret");
        var protector = Protector(2, (1, oldKey), (2, newKey));

        var lockedWithNew = protector.Protect("new-secret");

        Assert.Equal(2, protector.CurrentVersion);
        Assert.Equal("old-secret", protector.Unprotect(lockedWithOld, 1));
        Assert.Equal("new-secret", protector.Unprotect(lockedWithNew, 2));
        Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(lockedWithNew, 1));
    }

    [Fact]
    public void A_missing_key_says_how_to_make_and_set_one()
    {
        var protector = Protector(3, (1, KeyText(1)));

        var error = Assert.Throws<InvalidOperationException>(() => protector.Protect("secret"));

        Assert.Contains("Payments__Keys__3", error.Message);
        Assert.Contains("openssl rand -base64 32", error.Message);
    }

    [Fact]
    public void A_key_that_is_not_base64_is_refused_with_a_clear_message()
    {
        var protector = Protector(1, (1, "this is not base64!"));

        var error = Assert.Throws<InvalidOperationException>(() => protector.Protect("secret"));

        Assert.Contains("not base64", error.Message);
    }

    [Fact]
    public void A_key_of_the_wrong_length_is_refused_with_a_clear_message()
    {
        var protector = Protector(1, (1, Convert.ToBase64String(new byte[16])));

        var error = Assert.Throws<InvalidOperationException>(() => protector.Protect("secret"));

        Assert.Contains("32 bytes", error.Message);
    }

    [Fact]
    public void An_empty_secret_is_refused()
    {
        Assert.Throws<ArgumentException>(() => WithOneKey().Protect(string.Empty));
    }
}
