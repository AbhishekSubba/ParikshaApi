namespace Pariksha.Domain.Catalog;

public static class SeriesStatuses
{
    public const string Draft = "draft";
    public const string Published = "published";
    public const string Archived = "archived";

    public static bool IsValid(string? value) => value is Draft or Published or Archived;

    /// <summary>The React app's SeriesStatus has draft and published.</summary>
    public static bool IsEditable(string? value) => value is Draft or Published;
}

public static class SeriesLimits
{
    public const int MinNameLength = 5;
    public const int MaxNameLength = 100;
    public const int MaxTaglineLength = 200;
    public const int MinValidityMonths = 1;
    public const int MaxValidityMonths = 36;
    public const decimal MinPrice = 1m;
    public const decimal MaxPrice = 1_000_000m;
    public const int MinCouponCodeLength = 4;
    public const int MaxCouponCodeLength = 16;
    public const int MaxPercentOff = 90;
    public const int MaxGrantEmails = 200;

    /// <summary>Mentioned by the React app as the longest a series can run, in days, for a grant.</summary>
    public const int MaxGrantDays = 1100;
}

public static class CouponKinds
{
    public const string Percent = "percent";
    public const string Amount = "amount";

    public static bool IsValid(string? value) => value is Percent or Amount;
}

public static class SubscriptionSources
{
    public const string Purchase = "purchase";
    public const string Manual = "manual";
    public const string Batch = "batch";
}
