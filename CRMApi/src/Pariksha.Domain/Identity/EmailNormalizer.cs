namespace Pariksha.Domain.Identity;

/// <summary>
/// Turns what a person typed into the two forms we store.
/// Email is trimmed and lower case, and is what we show.
/// Key is what we compare. For Gmail it also drops the dots and the "+tag", because Google treats
/// john.doe+exam@gmail.com and johndoe@gmail.com as one mailbox. Without this, an admin who invites
/// "johndoe@gmail.com" would lock out a student whose Google token says "john.doe@gmail.com".
/// </summary>
public static class EmailNormalizer
{
    public static bool TryNormalize(string? value, out string email, out string key)
    {
        email = string.Empty;
        key = string.Empty;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim().ToLowerInvariant();
        var at = trimmed.LastIndexOf('@');
        if (at <= 0 || at == trimmed.Length - 1 || trimmed.Contains(' '))
        {
            return false;
        }

        var local = trimmed[..at];
        var domain = trimmed[(at + 1)..];

        email = trimmed;

        if (domain is "gmail.com" or "googlemail.com")
        {
            var plus = local.IndexOf('+');
            if (plus >= 0)
            {
                local = local[..plus];
            }

            local = local.Replace(".", string.Empty, StringComparison.Ordinal);
            if (local.Length == 0)
            {
                email = string.Empty;
                return false;
            }

            domain = "gmail.com";
        }

        key = $"{local}@{domain}";
        return true;
    }
}
