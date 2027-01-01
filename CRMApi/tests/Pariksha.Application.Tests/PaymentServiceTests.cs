using System.Security.Cryptography;
using System.Text;
using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Catalog;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Tests;

public sealed class PaymentServiceTests
{
    private const string OrderId = "order_Nx1";
    private const string RazorpayPaymentId = "pay_Nx1";
    private const string Slug = "jee-main-2027";

    private readonly IPaymentRepository _payments = Substitute.For<IPaymentRepository>();
    private readonly IFeeRepository _fees = Substitute.For<IFeeRepository>();
    private readonly ISeriesRepository _seriesRepository = Substitute.For<ISeriesRepository>();
    private readonly ISeriesService _seriesService = Substitute.For<ISeriesService>();
    private readonly IExamPlanService _examPlans = Substitute.For<IExamPlanService>();
    private readonly ITenantRepository _tenants = Substitute.For<ITenantRepository>();
    private readonly IAccountRepository _accounts = Substitute.For<IAccountRepository>();
    private readonly IRazorpayGateway _gateway = Substitute.For<IRazorpayGateway>();
    private readonly FakeClock _clock = new();

    public PaymentServiceTests()
    {
        _accounts.GetAsync(CrmTestData.StudentId, Arg.Any<CancellationToken>()).Returns(new UserAccount
        {
            Id = CrmTestData.StudentId,
            TenantId = TestData.TenantId,
            FullName = "Ananya Iyer",
            Email = "ananya.iyer@gmail.com",
            Role = Roles.Student,
        });
        _tenants.GetAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(TestData.ExistingTenant());
        _tenants.GetBySlugAsync("kota-classes", Arg.Any<CancellationToken>()).Returns(TestData.ExistingTenant());
    }

    private PaymentService Service(bool withTenant = true) => new(
        _payments,
        _fees,
        _seriesRepository,
        _seriesService,
        _examPlans,
        _tenants,
        _accounts,
        _gateway,
        new FakeSecretProtector(),
        CrmTestData.SignedIn(CrmTestData.StudentId, withTenant ? TestData.TenantId : null, Roles.Student),
        _clock,
        new CheckoutRequestValidator(),
        new VerifyPaymentRequestValidator());

    private void SettingsAre(PaymentSettingsRecord? settings) =>
        _payments.GetSettingsAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(Task.FromResult(settings));

    // ================================================================== Checkout

    private void SeriesQuoteIs(decimal price, decimal discount, string? coupon = null)
    {
        _seriesService.QuoteAsync(Slug, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Result<QuoteDto>.Success(new QuoteDto
            {
                SeriesId = CrmTestData.SeriesId,
                Price = price,
                Discount = discount,
                Payable = price - discount,
                CouponCode = coupon,
            }));
        _seriesRepository.GetPublishedBySlugAsync(TestData.TenantId, Slug, Arg.Any<CancellationToken>())
            .Returns(new SeriesRecord { Id = CrmTestData.SeriesId, Slug = Slug, Name = "JEE Main 2027 Test Series" });
    }

    private void GatewayCreatesOrder(long paise = 135000) =>
        _gateway.CreateOrderAsync(Arg.Any<RazorpayCredentials>(), Arg.Any<long>(), Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>())
            .Returns(Result<RazorpayOrder>.Success(new RazorpayOrder(OrderId, paise, "INR")));

    private NewOnlinePayment? _saved;

    private void CreateWillAnswer(string code) =>
        _payments.CreateAsync(TestData.TenantId, Arg.Do<NewOnlinePayment>(payment => _saved = payment), Arg.Any<CancellationToken>()).Returns(code);

    [Fact]
    public async Task Checking_out_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).CheckoutAsync(new CheckoutRequest { Kind = "fee" }, CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task A_request_that_fails_the_form_rules_never_reaches_razorpay()
    {
        var result = await Service().CheckoutAsync(new CheckoutRequest { Kind = "series" }, CancellationToken.None);

        Assert.Contains("seriesSlug", result.Error.Details!.Keys);
        await _gateway.DidNotReceiveWithAnyArgs().CreateOrderAsync(default!, default, default!, default!, default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_institute_that_has_not_turned_on_online_payments_cannot_take_them(bool hasSettings)
    {
        SettingsAre(hasSettings ? CrmTestData.PaymentSettings(enabled: false) : null);

        var result = await Service().CheckoutAsync(new CheckoutRequest { Kind = "series", SeriesSlug = Slug }, CancellationToken.None);

        Assert.Equal("PAYMENTS_NOT_ENABLED", result.Error.Code);
        Assert.Equal(ErrorType.Conflict, result.Error.Type);
        await _gateway.DidNotReceiveWithAnyArgs().CreateOrderAsync(default!, default, default!, default!, default);
    }

    [Fact]
    public async Task A_yearly_plan_is_bought_at_the_quoted_price_with_its_coupon()
    {
        var planId = Guid.NewGuid();
        var couponId = Guid.NewGuid();
        SettingsAre(CrmTestData.PaymentSettings());
        _examPlans.QuoteAsync(planId, "YEAR20", Arg.Any<CancellationToken>()).Returns(Result<ExamPlanQuoteDto>.Success(
            new ExamPlanQuoteDto { PlanId = planId, Name = "SSC year", Price = 500m, Discount = 100m, Payable = 400m, CouponCode = "YEAR20" }));
        _seriesRepository.FindCouponAsync(TestData.TenantId, "YEAR20", Arg.Any<CancellationToken>()).Returns(new CouponRecord { Id = couponId, Code = "YEAR20" });
        GatewayCreatesOrder(40000);
        CreateWillAnswer("ok");

        var result = await Service().CheckoutAsync(new CheckoutRequest { Kind = "plan", PlanId = planId, CouponCode = " YEAR20 " }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(40000, result.Value.AmountPaise);
        Assert.Equal("SSC year", result.Value.Description);
        Assert.Equal((planId, couponId, 500m, 100m, 400m), (_saved!.ExamPlanId, _saved.CouponId, _saved.ListPrice, _saved.Discount, _saved.Amount));
        Assert.Null(_saved.SeriesId);
    }

    [Fact]
    public async Task A_yearly_plan_that_cannot_be_quoted_never_reaches_razorpay()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        _examPlans.QuoteAsync(Arg.Any<Guid>(), Arg.Any<string?>(), Arg.Any<CancellationToken>()).Returns(Result<ExamPlanQuoteDto>.Failure(Errors.ExamPlanNotFound));

        var missing = await Service().CheckoutAsync(new CheckoutRequest { Kind = "plan" }, CancellationToken.None);
        var offSale = await Service().CheckoutAsync(new CheckoutRequest { Kind = "plan", PlanId = Guid.NewGuid() }, CancellationToken.None);

        Assert.Contains("planId", missing.Error.Details!.Keys);
        Assert.Equal("EXAM_PLAN_NOT_FOUND", offSale.Error.Code);
        await _gateway.DidNotReceiveWithAnyArgs().CreateOrderAsync(default!, default, default!, default!, default);
    }

    [Fact]
    public async Task A_series_is_bought_at_the_price_the_series_page_showed_with_the_coupon_applied()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        SeriesQuoteIs(1500m, 150m, "SAVE10");
        var couponId = Guid.NewGuid();
        _seriesRepository.FindCouponAsync(TestData.TenantId, "SAVE10", Arg.Any<CancellationToken>()).Returns(new CouponRecord { Id = couponId, Code = "SAVE10" });
        GatewayCreatesOrder(135000);
        CreateWillAnswer("ok");

        var result = await Service().CheckoutAsync(
            new CheckoutRequest { Kind = "series", SeriesSlug = "  JEE-Main-2027 ", CouponCode = " save10 " },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        var checkout = result.Value;
        Assert.Equal(OrderId, checkout.OrderId);
        Assert.Equal(CrmTestData.KeyId, checkout.KeyId);
        Assert.Equal(1350m, checkout.Amount);
        Assert.Equal(135000L, checkout.AmountPaise);
        Assert.Equal("INR", checkout.Currency);
        Assert.Equal("Kota Classes", checkout.Name);
        Assert.Equal("JEE Main 2027 Test Series", checkout.Description);
        Assert.Equal("Ananya Iyer", checkout.Prefill.Name);
        Assert.Equal("ananya.iyer@gmail.com", checkout.Prefill.Email);

        Assert.NotNull(_saved);
        Assert.Equal(checkout.PaymentId, _saved.Id);
        Assert.Equal(CrmTestData.StudentId, _saved.StudentId);
        Assert.Equal("series", _saved.Kind);
        Assert.Equal(CrmTestData.SeriesId, _saved.SeriesId);
        Assert.Equal(couponId, _saved.CouponId);
        Assert.Equal(1500m, _saved.ListPrice);
        Assert.Equal(150m, _saved.Discount);
        Assert.Equal(1350m, _saved.Amount);
        Assert.Equal(OrderId, _saved.OrderId);
    }

    [Fact]
    public async Task The_order_is_made_with_the_institutes_own_keys_for_the_amount_in_paise()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        SeriesQuoteIs(1499.50m, 0m);
        GatewayCreatesOrder();
        CreateWillAnswer("ok");

        await Service().CheckoutAsync(new CheckoutRequest { Kind = "series", SeriesSlug = Slug }, CancellationToken.None);

        await _gateway.Received(1).CreateOrderAsync(
            Arg.Is<RazorpayCredentials>(keys => keys.KeyId == CrmTestData.KeyId && keys.KeySecret == CrmTestData.KeySecret),
            149950L,
            Arg.Is<string>(receipt => receipt.Length == 32),
            Arg.Is<IReadOnlyDictionary<string, string>>(notes => notes["kind"] == "series" && notes["student_id"] == CrmTestData.StudentId.ToString()),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_series_with_no_coupon_has_no_coupon_on_the_payment()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        SeriesQuoteIs(1500m, 0m);
        GatewayCreatesOrder(150000);
        CreateWillAnswer("ok");

        await Service().CheckoutAsync(new CheckoutRequest { Kind = "series", SeriesSlug = Slug }, CancellationToken.None);

        Assert.Null(_saved!.CouponId);
        await _seriesRepository.DidNotReceiveWithAnyArgs().FindCouponAsync(default, default!, default);
    }

    [Fact]
    public async Task A_coupon_the_series_page_would_refuse_stops_the_checkout()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        _seriesService.QuoteAsync(Slug, "BADCODE", Arg.Any<CancellationToken>()).Returns(Result<QuoteDto>.Failure(Errors.CouponInvalid("This code is not valid.")));

        var result = await Service().CheckoutAsync(new CheckoutRequest { Kind = "series", SeriesSlug = Slug, CouponCode = "BADCODE" }, CancellationToken.None);

        Assert.Equal("COUPON_INVALID", result.Error.Code);
        await _gateway.DidNotReceiveWithAnyArgs().CreateOrderAsync(default!, default, default!, default!, default);
    }

    [Fact]
    public async Task A_series_that_a_coupon_makes_free_cannot_go_through_razorpay()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        SeriesQuoteIs(1500m, 1500m, "FREE100");
        _seriesRepository.FindCouponAsync(TestData.TenantId, "FREE100", Arg.Any<CancellationToken>()).Returns(new CouponRecord { Id = Guid.NewGuid() });

        var result = await Service().CheckoutAsync(new CheckoutRequest { Kind = "series", SeriesSlug = Slug, CouponCode = "FREE100" }, CancellationToken.None);

        Assert.Contains("couponCode", result.Error.Details!.Keys);
        await _gateway.DidNotReceiveWithAnyArgs().CreateOrderAsync(default!, default, default!, default!, default);
    }

    [Fact]
    public async Task When_razorpay_refuses_the_order_nothing_is_saved()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        SeriesQuoteIs(1500m, 0m);
        _gateway.CreateOrderAsync(Arg.Any<RazorpayCredentials>(), Arg.Any<long>(), Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string>>(), Arg.Any<CancellationToken>())
            .Returns(Result<RazorpayOrder>.Failure(Errors.GatewayFailed("Razorpay is not reachable.")));

        var result = await Service().CheckoutAsync(new CheckoutRequest { Kind = "series", SeriesSlug = Slug }, CancellationToken.None);

        Assert.Equal("PAYMENT_GATEWAY_ERROR", result.Error.Code);
        Assert.Equal(ErrorType.BadGateway, result.Error.Type);
        await _payments.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default);
    }

    [Theory]
    [InlineData("series_not_found", "SERIES_NOT_FOUND")]
    [InlineData("plan_not_found", "FEE_PLAN_NOT_FOUND")]
    public async Task A_payment_the_database_cannot_place_says_why(string code, string error)
    {
        SettingsAre(CrmTestData.PaymentSettings());
        SeriesQuoteIs(1500m, 0m);
        GatewayCreatesOrder(150000);
        CreateWillAnswer(code);

        var result = await Service().CheckoutAsync(new CheckoutRequest { Kind = "series", SeriesSlug = Slug }, CancellationToken.None);

        Assert.Equal(error, result.Error.Code);
    }

    [Fact]
    public async Task An_answer_the_service_does_not_know_is_a_bug_and_throws()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        SeriesQuoteIs(1500m, 0m);
        GatewayCreatesOrder(150000);
        CreateWillAnswer("surprise");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Service().CheckoutAsync(new CheckoutRequest { Kind = "series", SeriesSlug = Slug }, CancellationToken.None));
    }

    // ---- Paying a fee instalment ----

    private void FeeRowIs(FeeRowRecord? row)
    {
        IReadOnlyList<FeeRowRecord> rows = row is null ? [] : [row];
        _fees.ListAsync(TestData.TenantId, Arg.Is<FeeFilter>(filter => filter.StudentId == CrmTestData.StudentId), Arg.Any<CancellationToken>()).Returns(rows);
    }

    [Fact]
    public async Task A_fee_payment_defaults_to_the_next_instalment()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        FeeRowIs(CrmTestData.FeeRow());
        GatewayCreatesOrder(3250000);
        CreateWillAnswer("ok");

        var result = await Service().CheckoutAsync(new CheckoutRequest { Kind = "fee" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(32500m, result.Value.Amount);
        Assert.Equal(3250000L, result.Value.AmountPaise);
        Assert.Equal("Course fee, instalment 2", result.Value.Description);
        Assert.Equal("fee", _saved!.Kind);
        Assert.Null(_saved.SeriesId);
        Assert.Equal(32500m, _saved.ListPrice);
        Assert.Equal(0m, _saved.Discount);
    }

    [Fact]
    public async Task A_student_may_pay_a_different_amount_up_to_the_balance()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        FeeRowIs(CrmTestData.FeeRow());
        GatewayCreatesOrder(2000000);
        CreateWillAnswer("ok");

        var result = await Service().CheckoutAsync(new CheckoutRequest { Kind = "fee", Amount = 20000m }, CancellationToken.None);

        Assert.Equal(20000m, result.Value.Amount);
        Assert.Equal("Course fee", result.Value.Description);
    }

    [Fact]
    public async Task More_than_the_balance_is_refused()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        FeeRowIs(CrmTestData.FeeRow());

        var result = await Service().CheckoutAsync(new CheckoutRequest { Kind = "fee", Amount = 70000m }, CancellationToken.None);

        Assert.Contains("amount", result.Error.Details!.Keys);
        await _gateway.DidNotReceiveWithAnyArgs().CreateOrderAsync(default!, default, default!, default!, default);
    }

    [Fact]
    public async Task A_paid_up_student_has_nothing_to_pay()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        FeeRowIs(CrmTestData.FeeRow(total: 108000m, paid: 108000m, status: FeeStatuses.PaidInFull));

        var result = await Service().CheckoutAsync(new CheckoutRequest { Kind = "fee" }, CancellationToken.None);

        Assert.Contains("amount", result.Error.Details!.Keys);
    }

    [Fact]
    public async Task A_student_without_a_plan_cannot_pay_a_fee()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        FeeRowIs(null);

        var result = await Service().CheckoutAsync(new CheckoutRequest { Kind = "fee" }, CancellationToken.None);

        Assert.Equal("FEE_PLAN_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task Less_than_one_rupee_is_not_enough_for_razorpay()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        FeeRowIs(CrmTestData.FeeRow());

        var result = await Service().CheckoutAsync(new CheckoutRequest { Kind = "fee", Amount = 0.50m }, CancellationToken.None);

        Assert.Contains("amount", result.Error.Details!.Keys);
        await _gateway.DidNotReceiveWithAnyArgs().CreateOrderAsync(default!, default, default!, default!, default);
    }

    // ================================================================== Verifying what the browser says

    private static string Signature(string orderId = OrderId, string paymentId = RazorpayPaymentId, string secret = CrmTestData.KeySecret) =>
        RazorpaySignatures.Sign($"{orderId}|{paymentId}", secret);

    private static VerifyPaymentRequest Verify(string? signature = null, string orderId = OrderId) => new()
    {
        PaymentId = CrmTestData.PaymentId,
        RazorpayOrderId = orderId,
        RazorpayPaymentId = RazorpayPaymentId,
        RazorpaySignature = signature ?? Signature(orderId),
    };

    private void PaymentExists(PaymentLookupRecord? payment) =>
        _payments.FindAsync(TestData.TenantId, CrmTestData.PaymentId, null, null, CancellationToken.None).Returns(Task.FromResult(payment));

    [Fact]
    public async Task A_payment_the_signature_proves_is_marked_paid_and_the_receipt_is_returned()
    {
        PaymentExists(CrmTestData.PaymentRow());
        SettingsAre(CrmTestData.PaymentSettings());
        var receiptId = Guid.NewGuid();
        _payments.MarkPaidAsync(TestData.TenantId, CrmTestData.PaymentId, RazorpayPaymentId, null, _clock.UtcNow, CancellationToken.None)
            .Returns(new PaymentPaidRecord { Code = "ok", NewlyPaid = true, ReceiptId = receiptId, ReceiptNumber = "R-2026-27/0007" });

        var result = await Service().VerifyAsync(Verify(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(CrmTestData.PaymentId, result.Value.PaymentId);
        Assert.Equal("paid", result.Value.Status);
        Assert.Equal(receiptId, result.Value.ReceiptId);
        Assert.Equal("R-2026-27/0007", result.Value.ReceiptNumber);
    }

    [Fact]
    public async Task A_signature_in_capital_letters_is_still_the_same_signature()
    {
        PaymentExists(CrmTestData.PaymentRow());
        SettingsAre(CrmTestData.PaymentSettings());
        _payments.MarkPaidAsync(TestData.TenantId, CrmTestData.PaymentId, RazorpayPaymentId, null, _clock.UtcNow, CancellationToken.None)
            .Returns(new PaymentPaidRecord { Code = "ok", NewlyPaid = true });

        var result = await Service().VerifyAsync(Verify(Signature().ToUpperInvariant()), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task A_signature_made_with_another_secret_is_refused_and_nothing_is_paid()
    {
        PaymentExists(CrmTestData.PaymentRow());
        SettingsAre(CrmTestData.PaymentSettings());

        var result = await Service().VerifyAsync(Verify(Signature(secret: "someone-elses-secret")), CancellationToken.None);

        Assert.Equal("PAYMENT_SIGNATURE_INVALID", result.Error.Code);
        await _payments.DidNotReceiveWithAnyArgs().MarkPaidAsync(default, default, default, default, default, default);
    }

    [Fact]
    public async Task An_order_that_is_not_the_one_made_for_this_payment_is_refused()
    {
        PaymentExists(CrmTestData.PaymentRow(orderId: "order_Other"));
        SettingsAre(CrmTestData.PaymentSettings());

        var result = await Service().VerifyAsync(Verify(), CancellationToken.None);

        Assert.Equal("PAYMENT_SIGNATURE_INVALID", result.Error.Code);
        await _payments.DidNotReceiveWithAnyArgs().MarkPaidAsync(default, default, default, default, default, default);
    }

    [Fact]
    public async Task Another_students_payment_looks_like_a_payment_that_does_not_exist()
    {
        PaymentExists(CrmTestData.PaymentRow(studentId: Guid.NewGuid()));
        SettingsAre(CrmTestData.PaymentSettings());

        var result = await Service().VerifyAsync(Verify(), CancellationToken.None);

        Assert.Equal("PAYMENT_NOT_FOUND", result.Error.Code);
        await _payments.DidNotReceiveWithAnyArgs().MarkPaidAsync(default, default, default, default, default, default);
    }

    [Fact]
    public async Task A_payment_that_does_not_exist_is_not_found()
    {
        PaymentExists(null);

        var result = await Service().VerifyAsync(Verify(), CancellationToken.None);

        Assert.Equal("PAYMENT_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task An_institute_that_removed_its_settings_cannot_confirm_a_payment()
    {
        PaymentExists(CrmTestData.PaymentRow());
        SettingsAre(null);

        var result = await Service().VerifyAsync(Verify(), CancellationToken.None);

        Assert.Equal("PAYMENTS_NOT_ENABLED", result.Error.Code);
    }

    [Fact]
    public async Task A_check_with_a_missing_piece_is_refused_before_anything_is_looked_up()
    {
        var result = await Service().VerifyAsync(Verify() with { RazorpaySignature = "" }, CancellationToken.None);

        Assert.Contains("razorpaySignature", result.Error.Details!.Keys);
        await _payments.DidNotReceiveWithAnyArgs().FindAsync(default, default, default, default, default);
    }

    [Theory]
    [InlineData("refunded", "PAYMENT_NOT_PENDING")]
    [InlineData("not_found", "PAYMENT_NOT_FOUND")]
    public async Task A_payment_the_database_will_not_mark_paid_says_why(string code, string error)
    {
        PaymentExists(CrmTestData.PaymentRow());
        SettingsAre(CrmTestData.PaymentSettings());
        _payments.MarkPaidAsync(TestData.TenantId, CrmTestData.PaymentId, RazorpayPaymentId, null, _clock.UtcNow, CancellationToken.None)
            .Returns(new PaymentPaidRecord { Code = code });

        var result = await Service().VerifyAsync(Verify(), CancellationToken.None);

        Assert.Equal(error, result.Error.Code);
    }

    // ---- The browser says it failed ----

    [Fact]
    public async Task A_failure_the_browser_reports_is_written_down_for_the_students_own_payment()
    {
        PaymentExists(CrmTestData.PaymentRow());

        var result = await Service().ReportFailureAsync(
            new PaymentFailedRequest { PaymentId = CrmTestData.PaymentId, Reason = " Card declined " },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _payments.Received(1).MarkFailedAsync(TestData.TenantId, CrmTestData.PaymentId, "Card declined", CancellationToken.None);
    }

    [Fact]
    public async Task A_student_cannot_report_a_failure_on_someone_elses_payment()
    {
        PaymentExists(CrmTestData.PaymentRow(studentId: Guid.NewGuid()));

        var result = await Service().ReportFailureAsync(new PaymentFailedRequest { PaymentId = CrmTestData.PaymentId }, CancellationToken.None);

        Assert.Equal("PAYMENT_NOT_FOUND", result.Error.Code);
        await _payments.DidNotReceiveWithAnyArgs().MarkFailedAsync(default, default, default, default);
    }

    [Fact]
    public async Task A_failure_without_a_payment_is_refused()
    {
        var result = await Service().ReportFailureAsync(new PaymentFailedRequest(), CancellationToken.None);

        Assert.Contains("paymentId", result.Error.Details!.Keys);
    }

    // ---- The student's own history ----

    [Fact]
    public async Task A_student_sees_their_own_payments()
    {
        IReadOnlyList<PaymentHistoryRecord> history =
        [
            new PaymentHistoryRecord
            {
                Id = CrmTestData.PaymentId,
                Title = "JEE Main 2027 Test Series",
                Amount = 1350m,
                Status = PaymentStatuses.Paid,
                Method = "UPI",
                OccurredOn = new DateOnly(2026, 12, 1),
                SeriesSlug = Slug,
                ReceiptNumber = "R-2026-27/0007",
            },
        ];
        _payments.ListMineAsync(TestData.TenantId, CrmTestData.StudentId, Arg.Any<CancellationToken>()).Returns(history);

        var result = await Service().ListMineAsync(CancellationToken.None);

        var payment = Assert.Single(result.Value);
        Assert.Equal("JEE Main 2027 Test Series", payment.Title);
        Assert.Equal(1350m, payment.Amount);
        Assert.Equal("R-2026-27/0007", payment.ReceiptNumber);
        Assert.Equal(Slug, payment.SeriesSlug);
    }

    [Fact]
    public async Task A_student_reads_only_their_own_receipt()
    {
        var id = Guid.NewGuid();
        _fees.GetReceiptAsync(TestData.TenantId, id, CrmTestData.StudentId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<ReceiptRecord?>(null));

        var result = await Service().GetMyReceiptAsync(id, CancellationToken.None);

        Assert.Equal("RECEIPT_NOT_FOUND", result.Error.Code);
        await _fees.Received(1).GetReceiptAsync(TestData.TenantId, id, CrmTestData.StudentId, Arg.Any<CancellationToken>());
    }

    // ================================================================== The webhook

    private const string CapturedBody =
        """{"entity":"event","event":"payment.captured","payload":{"payment":{"entity":{"id":"pay_Nx1","order_id":"order_Nx1","method":"upi","created_at":1796460600,"status":"captured"}}}}""";

    private static readonly DateTimeOffset CapturedAt = DateTimeOffset.FromUnixTimeSeconds(1796460600);

    private static string Signed(string body) => RazorpaySignatures.Sign(body, CrmTestData.WebhookSecret);

    private void WebhookIsSetUp()
    {
        SettingsAre(CrmTestData.PaymentSettings());
        _payments.ClaimEventAsync(TestData.TenantId, Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        _payments.FindAsync(TestData.TenantId, null, OrderId, null, CancellationToken.None).Returns(Task.FromResult<PaymentLookupRecord?>(CrmTestData.PaymentRow()));
    }

    [Fact]
    public async Task A_webhook_for_an_institute_that_does_not_exist_is_not_found()
    {
        _tenants.GetBySlugAsync("nowhere", Arg.Any<CancellationToken>()).Returns(Task.FromResult<Pariksha.Domain.Tenancy.Tenant?>(null));

        var result = await Service().HandleWebhookAsync("nowhere", CapturedBody, Signed(CapturedBody), "evt_1", CancellationToken.None);

        Assert.Equal("PLATFORM_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task The_slug_in_the_address_may_be_in_any_case()
    {
        WebhookIsSetUp();
        _payments.MarkPaidAsync(TestData.TenantId, CrmTestData.PaymentId, RazorpayPaymentId, "upi", CapturedAt, CancellationToken.None)
            .Returns(new PaymentPaidRecord { Code = "ok", NewlyPaid = true });

        var result = await Service().HandleWebhookAsync(" Kota-Classes ", CapturedBody, Signed(CapturedBody), "evt_1", CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_institute_without_a_webhook_secret_cannot_receive_events(bool hasSettings)
    {
        SettingsAre(hasSettings ? CrmTestData.PaymentSettings(withWebhookSecret: false) : null);

        var result = await Service().HandleWebhookAsync("kota-classes", CapturedBody, Signed(CapturedBody), "evt_1", CancellationToken.None);

        Assert.Equal("WEBHOOK_SIGNATURE_INVALID", result.Error.Code);
        Assert.Equal(ErrorType.Unauthorized, result.Error.Type);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0123456789abcdef")]
    public async Task A_message_with_a_wrong_or_missing_signature_is_not_acted_on(string? signature)
    {
        WebhookIsSetUp();

        var result = await Service().HandleWebhookAsync("kota-classes", CapturedBody, signature, "evt_1", CancellationToken.None);

        Assert.Equal("WEBHOOK_SIGNATURE_INVALID", result.Error.Code);
        await _payments.DidNotReceiveWithAnyArgs().ClaimEventAsync(default, default!, default!, default);
        await _payments.DidNotReceiveWithAnyArgs().MarkPaidAsync(default, default, default, default, default, default);
    }

    [Fact]
    public async Task A_message_signed_with_the_wrong_secret_is_not_acted_on()
    {
        WebhookIsSetUp();

        var result = await Service().HandleWebhookAsync(
            "kota-classes",
            CapturedBody,
            RazorpaySignatures.Sign(CapturedBody, "someone-elses-secret"),
            "evt_1",
            CancellationToken.None);

        Assert.Equal("WEBHOOK_SIGNATURE_INVALID", result.Error.Code);
    }

    [Fact]
    public async Task A_signed_message_in_a_shape_we_do_not_know_is_accepted_so_razorpay_stops_retrying()
    {
        WebhookIsSetUp();
        const string body = "this is not json";

        var result = await Service().HandleWebhookAsync("kota-classes", body, Signed(body), "evt_1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _payments.DidNotReceiveWithAnyArgs().ClaimEventAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task A_payment_captured_marks_the_payment_paid_at_the_time_razorpay_says()
    {
        WebhookIsSetUp();
        _payments.MarkPaidAsync(TestData.TenantId, CrmTestData.PaymentId, RazorpayPaymentId, "upi", CapturedAt, CancellationToken.None)
            .Returns(new PaymentPaidRecord { Code = "ok", NewlyPaid = true });

        var result = await Service().HandleWebhookAsync("kota-classes", CapturedBody, Signed(CapturedBody), "evt_1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _payments.Received(1).ClaimEventAsync(TestData.TenantId, "evt_1", "payment.captured", Arg.Any<CancellationToken>());
        await _payments.Received(1).MarkPaidAsync(TestData.TenantId, CrmTestData.PaymentId, RazorpayPaymentId, "upi", CapturedAt, CancellationToken.None);
        await _payments.Received(1).FinishEventAsync(TestData.TenantId, "evt_1", "paid", CancellationToken.None);
    }

    [Fact]
    public async Task A_payment_that_was_already_paid_is_not_paid_twice()
    {
        WebhookIsSetUp();
        _payments.MarkPaidAsync(TestData.TenantId, CrmTestData.PaymentId, RazorpayPaymentId, "upi", CapturedAt, CancellationToken.None)
            .Returns(new PaymentPaidRecord { Code = "ok", NewlyPaid = false });

        await Service().HandleWebhookAsync("kota-classes", CapturedBody, Signed(CapturedBody), "evt_1", CancellationToken.None);

        await _payments.Received(1).FinishEventAsync(TestData.TenantId, "evt_1", "already-paid", CancellationToken.None);
    }

    [Fact]
    public async Task A_payment_the_database_will_not_mark_paid_is_noted_as_ignored()
    {
        WebhookIsSetUp();
        _payments.MarkPaidAsync(TestData.TenantId, CrmTestData.PaymentId, RazorpayPaymentId, "upi", CapturedAt, CancellationToken.None)
            .Returns(new PaymentPaidRecord { Code = "refunded" });

        await Service().HandleWebhookAsync("kota-classes", CapturedBody, Signed(CapturedBody), "evt_1", CancellationToken.None);

        await _payments.Received(1).FinishEventAsync(TestData.TenantId, "evt_1", "ignored", CancellationToken.None);
    }

    [Fact]
    public async Task An_order_paid_message_works_the_same_way()
    {
        WebhookIsSetUp();
        const string body =
            """{"event":"order.paid","payload":{"order":{"entity":{"id":"order_Nx1"}},"payment":{"entity":{"id":"pay_Nx1","order_id":"order_Nx1","method":"card"}}}}""";
        _payments.MarkPaidAsync(TestData.TenantId, CrmTestData.PaymentId, RazorpayPaymentId, "card", _clock.UtcNow, CancellationToken.None)
            .Returns(new PaymentPaidRecord { Code = "ok", NewlyPaid = true });

        var result = await Service().HandleWebhookAsync("kota-classes", body, Signed(body), "evt_2", CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _payments.Received(1).FinishEventAsync(TestData.TenantId, "evt_2", "paid", CancellationToken.None);
    }

    [Fact]
    public async Task A_payment_we_never_made_an_order_for_is_ignored()
    {
        WebhookIsSetUp();
        _payments.FindAsync(TestData.TenantId, null, OrderId, null, CancellationToken.None).Returns(Task.FromResult<PaymentLookupRecord?>(null));

        var result = await Service().HandleWebhookAsync("kota-classes", CapturedBody, Signed(CapturedBody), "evt_1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _payments.DidNotReceiveWithAnyArgs().MarkPaidAsync(default, default, default, default, default, default);
        await _payments.Received(1).FinishEventAsync(TestData.TenantId, "evt_1", "ignored", CancellationToken.None);
    }

    [Theory]
    [InlineData(true, "failed")]
    [InlineData(false, "ignored")]
    public async Task A_failed_payment_is_written_down_with_the_banks_reason(bool changed, string outcome)
    {
        WebhookIsSetUp();
        const string body =
            """{"event":"payment.failed","payload":{"payment":{"entity":{"id":"pay_Nx1","order_id":"order_Nx1","method":"card","error_description":"Card declined by bank"}}}}""";
        _payments.MarkFailedAsync(TestData.TenantId, CrmTestData.PaymentId, "Card declined by bank", CancellationToken.None).Returns(changed);

        await Service().HandleWebhookAsync("kota-classes", body, Signed(body), "evt_3", CancellationToken.None);

        await _payments.Received(1).FinishEventAsync(TestData.TenantId, "evt_3", outcome, CancellationToken.None);
    }

    [Fact]
    public async Task Events_we_do_not_act_on_are_acknowledged_and_noted()
    {
        WebhookIsSetUp();
        const string body = """{"event":"refund.processed","payload":{"refund":{"entity":{"id":"rfnd_1"}}}}""";

        var result = await Service().HandleWebhookAsync("kota-classes", body, Signed(body), "evt_4", CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _payments.DidNotReceiveWithAnyArgs().FindAsync(default, default, default, default, default);
        await _payments.Received(1).FinishEventAsync(TestData.TenantId, "evt_4", "ignored", CancellationToken.None);
    }

    [Fact]
    public async Task An_event_that_was_already_handled_is_acknowledged_and_not_handled_again()
    {
        WebhookIsSetUp();
        _payments.ClaimEventAsync(TestData.TenantId, "evt_1", "payment.captured", Arg.Any<CancellationToken>()).Returns(false);

        var result = await Service().HandleWebhookAsync("kota-classes", CapturedBody, Signed(CapturedBody), "evt_1", CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _payments.DidNotReceiveWithAnyArgs().MarkPaidAsync(default, default, default, default, default, default);
        await _payments.DidNotReceiveWithAnyArgs().FinishEventAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task Without_an_event_id_the_message_itself_names_the_event()
    {
        WebhookIsSetUp();
        _payments.MarkPaidAsync(TestData.TenantId, CrmTestData.PaymentId, RazorpayPaymentId, "upi", CapturedAt, CancellationToken.None)
            .Returns(new PaymentPaidRecord { Code = "ok", NewlyPaid = true });
        var expected = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(CapturedBody)));

        await Service().HandleWebhookAsync("kota-classes", CapturedBody, Signed(CapturedBody), "  ", CancellationToken.None);

        await _payments.Received(1).ClaimEventAsync(TestData.TenantId, expected, "payment.captured", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task When_handling_fails_the_event_is_released_so_razorpays_retry_is_handled_and_the_error_goes_up()
    {
        WebhookIsSetUp();
        _payments.MarkPaidAsync(TestData.TenantId, CrmTestData.PaymentId, RazorpayPaymentId, "upi", CapturedAt, CancellationToken.None)
            .Returns<PaymentPaidRecord>(_ => throw new InvalidOperationException("database is down"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Service().HandleWebhookAsync("kota-classes", CapturedBody, Signed(CapturedBody), "evt_1", CancellationToken.None));

        await _payments.Received(1).ReleaseEventAsync(TestData.TenantId, "evt_1", CancellationToken.None);
        await _payments.DidNotReceiveWithAnyArgs().FinishEventAsync(default, default!, default!, default);
    }
}
