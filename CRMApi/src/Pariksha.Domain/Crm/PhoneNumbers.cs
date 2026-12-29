using System.Text.RegularExpressions;

namespace Pariksha.Domain.Crm;

/// <summary>Indian mobile numbers: ten digits that start with 6, 7, 8 or 9. We store the ten digits and nothing else.</summary>
public static partial class PhoneNumbers
{
    [GeneratedRegex("^[6-9][0-9]{9}$")]
    private static partial Regex MobilePattern();

    /// <summary>
    /// Keeps only the digits and drops a leading country code (91) or trunk zero. Returns false when what is left is not a mobile number.
    /// "+91 98765-43210", "098765 43210" and "9876543210" are all the same number.
    /// </summary>
    public static bool TryNormalize(string? value, out string phone)
    {
        phone = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var digits = new string(value.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 12 && digits.StartsWith("91", StringComparison.Ordinal))
        {
            digits = digits[2..];
        }
        else if (digits.Length == 11 && digits[0] == '0')
        {
            digits = digits[1..];
        }

        if (!MobilePattern().IsMatch(digits))
        {
            return false;
        }

        phone = digits;
        return true;
    }

    /// <summary>"9876543210" becomes "98•••• 3210". The full number needs the reveal call, which is written down.</summary>
    public static string Mask(string? phone)
    {
        if (string.IsNullOrEmpty(phone) || phone.Length < 6)
        {
            return "••••";
        }

        return $"{phone[..2]}•••• {phone[^4..]}";
    }

    /// <summary>The digits of a search box, when there are enough of them to look inside phone numbers. Otherwise null.</summary>
    public static string? SearchDigits(string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return null;
        }

        var digits = new string(search.Where(char.IsAsciiDigit).ToArray());
        return digits.Length >= 3 ? digits : null;
    }
}
