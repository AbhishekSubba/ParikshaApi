using Pariksha.Domain.Catalog;

namespace Pariksha.Domain.Tests;

public class PricingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Series = Guid.NewGuid();

    private static CouponTerms Coupon(
        string kind = "percent",
        decimal value = 10,
        Guid? seriesId = null,
        int used = 0,
        int? max = null,
        bool active = true,
        DateTimeOffset? starts = null,
        DateTimeOffset? ends = null) =>
        new(seriesId, kind, value, used, max, active, starts ?? Now.AddDays(-1), ends);

    [Fact]
    public void A_coupon_for_a_yearly_plan_works_on_that_plan_only()
    {
        var plan = Guid.NewGuid();
        var coupon = Coupon() with { SeriesId = null, ExamPlanId = plan };

        Assert.Equal(CouponProblem.None, Pricing.CheckForPlan(coupon, plan, Now));
        Assert.Equal(CouponProblem.WrongItem, Pricing.CheckForPlan(coupon, Guid.NewGuid(), Now));
        Assert.Equal(CouponProblem.WrongItem, Pricing.Check(coupon, Series, Now));
        Assert.Equal(CouponProblem.WrongItem, Pricing.CheckForPlan(Coupon() with { SeriesId = null }, plan, Now));
        Assert.Equal(CouponProblem.NotFound, Pricing.CheckForPlan(null, plan, Now));
    }

    [Fact]
    public void Without_a_coupon_the_student_pays_the_price()
    {
        Assert.Equal(new PriceQuote(2999, 0, 2999), Pricing.Quote(2999, null));
    }

    [Theory]
    [InlineData(2999, 10, 299.90, 2699.10)]
    [InlineData(2999, 33, 989.67, 2009.33)]
    [InlineData(1499, 90, 1349.10, 149.90)]
    [InlineData(100, 1, 1, 99)]
    public void A_percent_coupon_takes_a_share_off(double price, double percent, double discount, double payable)
    {
        var quote = Pricing.Quote((decimal)price, Coupon("percent", (decimal)percent));

        Assert.Equal((decimal)discount, quote.Discount);
        Assert.Equal((decimal)payable, quote.Payable);
    }

    [Fact]
    public void A_percent_discount_rounds_to_paise()
    {
        // 7999 x 12.5% = 999.875, which is 999.88.
        var quote = Pricing.Quote(7999, Coupon("percent", 12.5m));

        Assert.Equal(999.88m, quote.Discount);
        Assert.Equal(6999.12m, quote.Payable);
    }

    [Fact]
    public void An_amount_coupon_takes_rupees_off()
    {
        var quote = Pricing.Quote(2999, Coupon("amount", 500));

        Assert.Equal(new PriceQuote(2999, 500, 2499), quote);
    }

    [Fact]
    public void A_coupon_never_makes_the_series_free()
    {
        var quote = Pricing.Quote(300, Coupon("amount", 500));

        Assert.Equal(299, quote.Discount);
        Assert.Equal(1, quote.Payable);
    }

    [Fact]
    public void A_one_rupee_series_has_no_room_for_a_discount()
    {
        Assert.Equal(new PriceQuote(1, 0, 1), Pricing.Quote(1, Coupon("percent", 50)));
    }

    [Fact]
    public void A_good_coupon_has_no_problem()
    {
        Assert.Equal(CouponProblem.None, Pricing.Check(Coupon(), Series, Now));
        Assert.Equal(CouponProblem.None, Pricing.Check(Coupon(seriesId: Series, max: 5, used: 4), Series, Now));
    }

    [Fact]
    public void Each_way_a_coupon_fails_has_its_own_problem()
    {
        Assert.Equal(CouponProblem.NotFound, Pricing.Check(null, Series, Now));
        Assert.Equal(CouponProblem.WrongItem, Pricing.Check(Coupon(seriesId: Guid.NewGuid()), Series, Now));
        Assert.Equal(CouponProblem.Inactive, Pricing.Check(Coupon(active: false), Series, Now));
        Assert.Equal(CouponProblem.NotStarted, Pricing.Check(Coupon(starts: Now.AddHours(1)), Series, Now));
        Assert.Equal(CouponProblem.Expired, Pricing.Check(Coupon(ends: Now.AddSeconds(-1)), Series, Now));
        Assert.Equal(CouponProblem.UsedUp, Pricing.Check(Coupon(max: 5, used: 5), Series, Now));
    }

    [Fact]
    public void A_coupon_stops_working_at_its_end_time_exactly()
    {
        Assert.Equal(CouponProblem.Expired, Pricing.Check(Coupon(ends: Now), Series, Now));
        Assert.Equal(CouponProblem.None, Pricing.Check(Coupon(ends: Now.AddTicks(1)), Series, Now));
    }

    [Theory]
    [InlineData("  early10 ", "EARLY10")]
    [InlineData("diwali25", "DIWALI25")]
    [InlineData(null, "")]
    public void A_code_is_trimmed_and_upper_case(string? typed, string stored)
    {
        Assert.Equal(stored, Pricing.NormalizeCode(typed));
    }

    [Theory]
    [InlineData("ABCD", true)]
    [InlineData("EARLY10", true)]
    [InlineData("ABCDEFGHIJKLMNOP", true)]
    [InlineData("ABC", false)]
    [InlineData("ABCDEFGHIJKLMNOPQ", false)]
    [InlineData("EARLY 10", false)]
    [InlineData("EARLY-10", false)]
    [InlineData("early10", false)]
    [InlineData("", false)]
    public void A_code_has_four_to_sixteen_letters_and_numbers(string code, bool valid)
    {
        Assert.Equal(valid, Pricing.IsValidCode(code));
    }

    [Fact]
    public void A_coupon_ending_on_a_day_works_until_midnight_in_india()
    {
        var endsAt = CouponDates.EndsAtFor(new DateOnly(2026, 12, 31));

        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.FromHours(5.5)), endsAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 31, 18, 30, 0, TimeSpan.Zero), endsAt.ToUniversalTime());
    }

    [Fact]
    public void The_end_date_reads_back_as_the_day_it_was_given()
    {
        var day = new DateOnly(2026, 12, 31);

        Assert.Equal(day, CouponDates.EndsOnFor(CouponDates.EndsAtFor(day)));
        Assert.Equal(day, CouponDates.EndsOnFor(CouponDates.EndsAtFor(day).ToUniversalTime()));
    }

    [Fact]
    public void Today_in_india_is_ahead_of_utc_in_the_evening()
    {
        // 20:00 UTC on 5 December is 01:30 on 6 December in India.
        Assert.Equal(new DateOnly(2026, 12, 6), CouponDates.TodayIn(new DateTimeOffset(2026, 12, 5, 20, 0, 0, TimeSpan.Zero)));
        Assert.Equal(new DateOnly(2026, 12, 5), CouponDates.TodayIn(new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero)));
    }
}

public class SeriesTextTests
{
    [Theory]
    [InlineData(0, 0, 0, "No tests yet")]
    [InlineData(1, 0, 0, "1 full test")]
    [InlineData(25, 0, 0, "25 full tests")]
    [InlineData(25, 60, 0, "25 full tests and 60 chapter tests")]
    [InlineData(0, 3, 1, "3 chapter tests and 1 sectional test")]
    [InlineData(25, 60, 4, "25 full tests, 60 chapter tests and 4 sectional tests")]
    [InlineData(1, 1, 1, "1 full test, 1 chapter test and 1 sectional test")]
    [InlineData(1200, 0, 0, "1,200 full tests")]
    public void The_summary_lists_the_kinds_of_test(int full, int chapter, int sectional, string expected)
    {
        Assert.Equal(expected, SeriesText.TestSummary(full, chapter, sectional));
    }

    [Fact]
    public void Defaults_name_the_exam()
    {
        Assert.Equal("Practice papers in the NEET UG pattern.", SeriesText.DefaultTagline("NEET UG"));
        Assert.Equal(3, SeriesText.DefaultFeatures("NEET UG").Length);
        Assert.Equal("Papers in the NEET UG pattern", SeriesText.DefaultFeatures("NEET UG")[0]);
    }
}

public class SeriesSlugTests
{
    [Theory]
    [InlineData("JEE Main 2027", "jee-main-2027")]
    [InlineData("  NEET UG 2027 — Full Series!  ", "neet-ug-2027-full-series")]
    [InlineData("SSC CGL Tier 1 (Mock)", "ssc-cgl-tier-1-mock")]
    [InlineData("a--b", "a-b")]
    [InlineData("---", "series")]
    [InlineData("", "series")]
    [InlineData(null, "series")]
    [InlineData("जेईई मेन", "series")]
    [InlineData("Café Exam", "caf-exam")]
    public void A_name_becomes_a_clean_address(string? name, string expected)
    {
        Assert.Equal(expected, SeriesSlug.From(name));
    }

    [Fact]
    public void A_long_name_is_cut_without_a_trailing_dash()
    {
        var slug = SeriesSlug.From(string.Join(' ', Enumerable.Repeat("physics", 30)));

        Assert.True(slug.Length <= SeriesSlug.MaxLength);
        Assert.False(slug.EndsWith('-'));
        Assert.StartsWith("physics-physics", slug);
    }

    [Fact]
    public void The_address_is_always_one_the_database_accepts()
    {
        foreach (var name in new[] { "JEE Main 2027", "x", "  Hello,   World  ", "99 problems" })
        {
            Assert.Matches("^[a-z0-9]+(-[a-z0-9]+)*$", SeriesSlug.From(name));
        }
    }
}
