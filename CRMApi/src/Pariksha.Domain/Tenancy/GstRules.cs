using System.Text.RegularExpressions;

namespace Pariksha.Domain.Tenancy;

/// <summary>Shape checks for the GST fields on an institute. The checksum digit is not verified.</summary>
public static partial class GstRules
{
    [GeneratedRegex("^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$")]
    private static partial Regex GstinPattern();

    [GeneratedRegex("^[0-9]{2}$")]
    private static partial Regex StateCodePattern();

    public static bool IsValidGstin(string? gstin) => gstin is not null && GstinPattern().IsMatch(gstin);

    public static bool IsValidStateCode(string? stateCode) => stateCode is not null && StateCodePattern().IsMatch(stateCode);

    /// <summary>The first two digits of a GSTIN are the state code of the registration.</summary>
    public static bool GstinMatchesState(string gstin, string stateCode) => gstin.Length >= 2 && gstin[..2] == stateCode;
}
