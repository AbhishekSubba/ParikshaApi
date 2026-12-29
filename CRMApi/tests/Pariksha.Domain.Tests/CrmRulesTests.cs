using Pariksha.Domain.Crm;

namespace Pariksha.Domain.Tests;

public sealed class PhoneNumberTests
{
    [Theory]
    [InlineData("9876543210", "9876543210")]
    [InlineData("+91 98765-43210", "9876543210")]
    [InlineData("919876543210", "9876543210")]
    [InlineData("098765 43210", "9876543210")]
    [InlineData("  70000 00001 ", "7000000001")]
    public void A_mobile_number_is_kept_as_ten_digits(string typed, string expected)
    {
        Assert.True(PhoneNumbers.TryNormalize(typed, out var phone));
        Assert.Equal(expected, phone);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12345")]
    [InlineData("5876543210")]
    [InlineData("98765432100")]
    [InlineData("not a number")]
    public void Anything_else_is_not_a_mobile_number(string? typed)
    {
        Assert.False(PhoneNumbers.TryNormalize(typed, out var phone));
        Assert.Equal(string.Empty, phone);
    }

    [Fact]
    public void A_masked_phone_shows_the_first_two_and_the_last_four_digits()
    {
        Assert.Equal("98•••• 3210", PhoneNumbers.Mask("9876543210"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    public void A_masked_phone_that_is_too_short_hides_everything(string? phone)
    {
        Assert.Equal("••••", PhoneNumbers.Mask(phone));
    }

    [Theory]
    [InlineData("98765", "98765")]
    [InlineData("98-76", "9876")]
    [InlineData("Rohan 123", "123")]
    public void Search_digits_need_at_least_three_digits(string search, string expected)
    {
        Assert.Equal(expected, PhoneNumbers.SearchDigits(search));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Ro")]
    [InlineData("98")]
    public void A_search_with_fewer_than_three_digits_does_not_look_inside_phone_numbers(string? search)
    {
        Assert.Null(PhoneNumbers.SearchDigits(search));
    }
}

public sealed class FeeMathTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);

    [Theory]
    [InlineData(120000, 0, 120000)]
    [InlineData(120000, 10, 108000)]
    [InlineData(95000, 15, 80750)]
    [InlineData(18000, 30, 12600)]
    [InlineData(14999, 10, 13499)]
    public void The_payable_fee_is_the_course_fee_less_the_scholarship_in_whole_rupees(decimal fee, decimal scholarship, decimal payable)
    {
        Assert.Equal(payable, FeeMath.Payable(fee, scholarship));
    }

    [Theory]
    [InlineData(12600, 12600, 1)]
    [InlineData(19999, 19999, 1)]
    [InlineData(20000, 10000, 2)]
    [InlineData(45000, 22500, 2)]
    [InlineData(59999, 30000, 2)]
    [InlineData(60000, 24000, 3)]
    [InlineData(108000, 43000, 3)]
    public void New_leads_are_quoted_with_the_standard_terms(decimal payable, decimal admission, int count)
    {
        var terms = FeeMath.DefaultTerms(payable);

        Assert.Equal(admission, terms.AdmissionPayment);
        Assert.Equal(count, terms.InstalmentCount);
    }

    [Fact]
    public void One_payment_has_no_date_on_the_quote()
    {
        var schedule = FeeMath.Schedule(12600m, 12600m, 1, Today);

        var only = Assert.Single(schedule);
        Assert.Equal(12600m, only.Amount);
        Assert.Null(only.DueOn);
    }

    [Fact]
    public void The_rest_is_split_in_equal_parts_on_the_fifteenth_of_the_next_months()
    {
        var schedule = FeeMath.Schedule(108000m, 43000m, 3, Today);

        Assert.Equal(3, schedule.Count);
        Assert.Equal(43000m, schedule[0].Amount);
        Assert.Null(schedule[0].DueOn);
        Assert.Equal(32500m, schedule[1].Amount);
        Assert.Equal(new DateOnly(2027, 1, 15), schedule[1].DueOn);
        Assert.Equal(32500m, schedule[2].Amount);
        Assert.Equal(new DateOnly(2027, 2, 15), schedule[2].DueOn);
    }

    [Fact]
    public void The_last_payment_takes_the_rounding_so_the_parts_add_up()
    {
        var schedule = FeeMath.Schedule(100001m, 40000m, 4, Today);

        Assert.Equal(100001m, schedule.Sum(part => part.Amount));
        Assert.Equal(schedule[1].Amount, schedule[2].Amount);
        Assert.NotEqual(schedule[1].Amount, schedule[3].Amount);
    }

    [Fact]
    public void An_admission_payment_larger_than_the_fee_is_cut_to_the_fee()
    {
        var schedule = FeeMath.Schedule(30000m, 50000m, 3, Today);

        Assert.Equal(30000m, schedule.Sum(part => part.Amount));
        Assert.Equal(30000m, schedule[0].Amount);
    }

    [Fact]
    public void The_dates_roll_over_the_end_of_the_year()
    {
        Assert.Equal(new DateOnly(2027, 1, 15), FeeMath.FifteenthAfter(new DateOnly(2026, 12, 31), 1));
        Assert.Equal(new DateOnly(2026, 12, 15), FeeMath.FifteenthAfter(new DateOnly(2026, 12, 1), 0));
    }

    [Fact]
    public void An_admission_plan_gives_every_payment_a_day_and_the_first_is_due_today()
    {
        var plan = FeeMath.AdmissionPlan(108000m, 43000m, 3, Today);

        Assert.All(plan, part => Assert.NotNull(part.DueOn));
        Assert.Equal(Today, plan[0].DueOn);
        Assert.Equal(108000m, plan.Sum(part => part.Amount));
    }

    [Theory]
    [InlineData(250, 100, 300)]
    [InlineData(249, 100, 200)]
    [InlineData(22500, 500, 22500)]
    [InlineData(43200, 1000, 43000)]
    public void Rounding_goes_to_the_nearest_multiple_with_halves_going_up(decimal value, decimal multiple, decimal expected)
    {
        Assert.Equal(expected, FeeMath.RoundTo(value, multiple));
    }
}

public sealed class GstSplitTests
{
    [Fact]
    public void An_amount_in_the_same_state_is_half_central_and_half_state_tax()
    {
        var parts = GstSplit.Split(1180m, 18m, sameState: true);

        Assert.Equal(1000m, parts.Taxable);
        Assert.Equal(90m, parts.Cgst);
        Assert.Equal(90m, parts.Sgst);
        Assert.Equal(0m, parts.Igst);
        Assert.Equal(1180m, parts.Total);
    }

    [Fact]
    public void An_amount_in_another_state_is_all_integrated_tax()
    {
        var parts = GstSplit.Split(1180m, 18m, sameState: false);

        Assert.Equal(1000m, parts.Taxable);
        Assert.Equal(0m, parts.Cgst);
        Assert.Equal(0m, parts.Sgst);
        Assert.Equal(180m, parts.Igst);
    }

    [Theory]
    [InlineData(999, true)]
    [InlineData(999, false)]
    [InlineData(1, true)]
    [InlineData(12345.67, true)]
    [InlineData(12345.67, false)]
    public void The_parts_always_add_up_to_what_was_paid(double paid, bool sameState)
    {
        var total = (decimal)paid;

        var parts = GstSplit.Split(total, 18m, sameState);

        Assert.Equal(total, parts.Total);
        Assert.Equal(parts.Cgst, parts.Sgst);
    }

    [Fact]
    public void An_odd_paisa_of_tax_stays_in_the_taxable_value()
    {
        // 999 / 1.18 = 846.61 taxable, so 152.39 of tax: each half is 76.19, and the odd paisa joins the taxable value.
        var parts = GstSplit.Split(999m, 18m, sameState: true);

        Assert.Equal(76.19m, parts.Cgst);
        Assert.Equal(76.19m, parts.Sgst);
        Assert.Equal(846.62m, parts.Taxable);
    }

    [Fact]
    public void An_institute_that_does_not_charge_gst_has_no_tax()
    {
        var parts = GstSplit.Split(5000m, 0m, sameState: true);

        Assert.Equal(5000m, parts.Taxable);
        Assert.Equal(0m, parts.Cgst + parts.Sgst + parts.Igst);
    }
}

public sealed class ReceiptNumberTests
{
    [Theory]
    [InlineData(ReceiptTypes.Receipt, 2026, 1, "R/2627/000001")]
    [InlineData(ReceiptTypes.TaxInvoice, 2026, 42, "INV/2627/000042")]
    [InlineData(ReceiptTypes.CreditNote, 2026, 7, "CN/2627/000007")]
    [InlineData(ReceiptTypes.Receipt, 2099, 123456, "R/9900/123456")]
    public void A_number_has_the_type_the_financial_year_and_a_counter(string docType, int financialYear, int sequence, string expected)
    {
        Assert.Equal(expected, ReceiptNumbers.Format(docType, financialYear, sequence));
    }
}

public sealed class RazorpaySignatureTests
{
    private const string Secret = "key-secret-123";

    [Fact]
    public void A_checkout_signature_made_with_the_secret_is_accepted()
    {
        var signature = RazorpaySignatures.Sign("order_A|pay_B", Secret);

        Assert.True(RazorpaySignatures.VerifyCheckout("order_A", "pay_B", signature, Secret));
    }

    [Fact]
    public void A_signature_made_with_another_secret_is_refused()
    {
        var signature = RazorpaySignatures.Sign("order_A|pay_B", "someone-elses-secret");

        Assert.False(RazorpaySignatures.VerifyCheckout("order_A", "pay_B", signature, Secret));
    }

    [Fact]
    public void A_signature_for_another_payment_is_refused()
    {
        var signature = RazorpaySignatures.Sign("order_A|pay_B", Secret);

        Assert.False(RazorpaySignatures.VerifyCheckout("order_A", "pay_OTHER", signature, Secret));
        Assert.False(RazorpaySignatures.VerifyCheckout("order_OTHER", "pay_B", signature, Secret));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("deadbeef")]
    public void A_missing_or_short_signature_is_refused(string? signature)
    {
        Assert.False(RazorpaySignatures.VerifyCheckout("order_A", "pay_B", signature, Secret));
        Assert.False(RazorpaySignatures.VerifyWebhook("{}", signature, Secret));
    }

    [Fact]
    public void A_webhook_is_checked_over_the_exact_body()
    {
        const string body = "{\"event\":\"payment.captured\"}";
        var signature = RazorpaySignatures.Sign(body, Secret);

        Assert.True(RazorpaySignatures.VerifyWebhook(body, signature, Secret));
        Assert.False(RazorpaySignatures.VerifyWebhook(body + " ", signature, Secret));
    }

    [Fact]
    public void Capital_letters_in_the_signature_are_fine()
    {
        var signature = RazorpaySignatures.Sign("order_A|pay_B", Secret).ToUpperInvariant();

        Assert.True(RazorpaySignatures.VerifyCheckout("order_A", "pay_B", signature, Secret));
    }

    [Fact]
    public void The_signature_is_the_known_hmac_sha256_of_the_message()
    {
        // Computed outside this code base: HMAC-SHA256 with the key "secret", in lower-case hex.
        Assert.Equal(
            "081fc8fde373f57b53486b9595ec23c66840fe0b387cf75043285a76ae40983c",
            RazorpaySignatures.Sign("order_9A33XWu170gUtm|pay_29QQoUBi66xm2f", "secret"));
    }
}

public sealed class IndiaTimeTests
{
    [Fact]
    public void Today_in_india_starts_at_half_past_six_in_the_evening_utc()
    {
        Assert.Equal(new DateOnly(2026, 12, 5), IndiaTime.Today(new DateTimeOffset(2026, 12, 5, 18, 29, 0, TimeSpan.Zero)));
        Assert.Equal(new DateOnly(2026, 12, 6), IndiaTime.Today(new DateTimeOffset(2026, 12, 5, 18, 30, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void The_start_of_an_indian_day_is_the_evening_before_in_utc()
    {
        var start = IndiaTime.StartOf(new DateOnly(2026, 12, 5));

        Assert.Equal(new DateTimeOffset(2026, 12, 4, 18, 30, 0, TimeSpan.Zero), start);
    }

    [Theory]
    [InlineData("2026-12-05", "2026-11-30")]
    [InlineData("2026-11-30", "2026-11-30")]
    [InlineData("2026-12-06", "2026-11-30")]
    [InlineData("2026-12-07", "2026-12-07")]
    public void A_week_runs_from_monday_to_sunday(string day, string monday)
    {
        Assert.Equal(DateOnly.Parse(monday), IndiaTime.WeekStart(DateOnly.Parse(day)));
    }

    [Fact]
    public void A_time_without_a_zone_means_india()
    {
        Assert.True(IndiaTime.TryParseDateTime("2026-12-05T16:00", out var parsed));

        Assert.Equal(new DateTimeOffset(2026, 12, 5, 10, 30, 0, TimeSpan.Zero), parsed.ToUniversalTime());
    }

    [Theory]
    [InlineData("2026-12-05T10:30:00Z")]
    [InlineData("2026-12-05T16:00:00+05:30")]
    [InlineData("2026-12-05T05:30:00-05:00")]
    public void A_time_with_its_own_zone_is_taken_as_given(string text)
    {
        Assert.True(IndiaTime.TryParseDateTime(text, out var parsed));

        Assert.Equal(new DateTimeOffset(2026, 12, 5, 10, 30, 0, TimeSpan.Zero), parsed.ToUniversalTime());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("tomorrow")]
    public void Anything_else_is_not_a_time(string? text)
    {
        Assert.False(IndiaTime.TryParseDateTime(text, out _));
    }

    [Theory]
    [InlineData("2026-03-31", 2025)]
    [InlineData("2026-04-01", 2026)]
    [InlineData("2026-12-05", 2026)]
    [InlineData("2027-03-31", 2026)]
    public void The_financial_year_starts_on_the_first_of_april(string day, int year)
    {
        Assert.Equal(year, IndiaTime.FinancialYear(DateOnly.Parse(day)));
    }
}

public sealed class LeadExamTests
{
    [Theory]
    [InlineData("JEE Main", "jee-main")]
    [InlineData("jee", "jee-main")]
    [InlineData("jee-advanced", "jee-advanced")]
    [InlineData("JEE Advanced", "jee-advanced")]
    [InlineData("NEET", "neet-ug")]
    [InlineData("NEET UG", "neet-ug")]
    [InlineData("UPSC Prelims", "upsc-prelims")]
    [InlineData("SSC CGL", "ssc-cgl")]
    [InlineData("ssc", "ssc-cgl")]
    [InlineData("Bank PO", "bank-po")]
    [InlineData("Banking", "bank-po")]
    public void An_exam_is_found_by_the_name_a_person_would_type(string typed, string code)
    {
        Assert.Equal(code, LeadExams.FindCode(typed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("GATE")]
    public void An_exam_we_do_not_teach_is_not_found(string? typed)
    {
        Assert.Null(LeadExams.FindCode(typed));
    }

    [Theory]
    [InlineData("jee-main", true)]
    [InlineData("neet-ug", true)]
    [InlineData("upsc-prelims", true)]
    [InlineData("ssc-cgl", false)]
    [InlineData("bank-po", false)]
    public void Only_ssc_and_banking_run_all_year(string code, bool hasTargetYear)
    {
        Assert.Equal(hasTargetYear, LeadExams.RunsEveryYear(code));
    }
}
