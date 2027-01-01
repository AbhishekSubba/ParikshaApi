using System.Text.RegularExpressions;

namespace Pariksha.Domain.Catalog;

/// <summary>Why a coupon cannot be used.</summary>
public enum CouponProblem
{
    None,
    NotFound,
    WrongItem,
    Inactive,
    NotStarted,
    Expired,
    UsedUp,
}

/// <summary>What the price check needs to know about a coupon.</summary>
public sealed record CouponTerms(
    Guid? SeriesId,
    string Kind,
    decimal Value,
    int UsedCount,
    int? MaxUses,
    bool Active,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    Guid? ExamPlanId = null);

/// <summary>The price a student pays. All three are in rupees, GST included, with at most two decimals.</summary>
public sealed record PriceQuote(decimal Price, decimal Discount, decimal Payable);

public static partial class Pricing
{
    /// <summary>The cheapest a series can be after a coupon. A coupon never makes a series free.</summary>
    public const decimal MinimumPayable = 1m;

    public static CouponProblem Check(CouponTerms? coupon, Guid seriesId, DateTimeOffset now) =>
        Check(coupon, coupon is { ExamPlanId: null } && (coupon.SeriesId is null || coupon.SeriesId == seriesId), now);

    /// <summary>A yearly plan takes only its own coupons: one for any series does not count.</summary>
    public static CouponProblem CheckForPlan(CouponTerms? coupon, Guid planId, DateTimeOffset now) =>
        Check(coupon, coupon?.ExamPlanId == planId, now);

    private static CouponProblem Check(CouponTerms? coupon, bool fits, DateTimeOffset now)
    {
        if (coupon is null)
        {
            return CouponProblem.NotFound;
        }

        if (!fits)
        {
            return CouponProblem.WrongItem;
        }

        if (!coupon.Active)
        {
            return CouponProblem.Inactive;
        }

        if (coupon.StartsAt > now)
        {
            return CouponProblem.NotStarted;
        }

        if (coupon.EndsAt is { } end && end <= now)
        {
            return CouponProblem.Expired;
        }

        if (coupon.MaxUses is { } max && coupon.UsedCount >= max)
        {
            return CouponProblem.UsedUp;
        }

        return CouponProblem.None;
    }

    /// <summary>The discount is rounded to paise in the student's favour, and the student always pays at least a rupee.</summary>
    public static PriceQuote Quote(decimal price, CouponTerms? coupon)
    {
        if (coupon is null)
        {
            return new PriceQuote(price, 0, price);
        }

        var raw = coupon.Kind == CouponKinds.Percent
            ? Math.Round(price * coupon.Value / 100m, 2, MidpointRounding.AwayFromZero)
            : coupon.Value;

        var discount = Math.Min(raw, Math.Max(price - MinimumPayable, 0));
        return new PriceQuote(price, discount, price - discount);
    }

    /// <summary>A code as stored: letters and numbers, upper case.</summary>
    public static string NormalizeCode(string? code) => (code ?? string.Empty).Trim().ToUpperInvariant();

    public static bool IsValidCode(string code) => CodePattern().IsMatch(code);

    [GeneratedRegex("^[A-Z0-9]{4,16}$")]
    private static partial Regex CodePattern();
}

/// <summary>
/// A coupon's end date is a calendar day in India. The database keeps the first moment the coupon stops working:
/// midnight at the start of the next day in IST.
/// </summary>
public static class CouponDates
{
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    public static DateTimeOffset EndsAtFor(DateOnly endsOn) =>
        new(endsOn.AddDays(1).ToDateTime(TimeOnly.MinValue), Ist);

    public static DateOnly EndsOnFor(DateTimeOffset endsAt) =>
        DateOnly.FromDateTime(endsAt.ToOffset(Ist).AddDays(-1).DateTime);

    public static DateOnly TodayIn(DateTimeOffset now) => DateOnly.FromDateTime(now.ToOffset(Ist).DateTime);
}
