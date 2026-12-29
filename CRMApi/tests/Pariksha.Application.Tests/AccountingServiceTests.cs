using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Tests;

public sealed class AccountingServiceTests
{
    private readonly IFeeRepository _fees = Substitute.For<IFeeRepository>();
    private readonly IPaymentRepository _payments = Substitute.For<IPaymentRepository>();
    private readonly IRazorpayGateway _gateway = Substitute.For<IRazorpayGateway>();
    private readonly FakeClock _clock = new();

    private AccountingService Service(bool withTenant = true) => new(
        _fees,
        _payments,
        _gateway,
        new FakeSecretProtector(),
        CrmTestData.SignedIn(TestData.AdminId, withTenant ? TestData.TenantId : null, Roles.Accounts),
        _clock,
        new RefundRequestValidator());

    private static LedgerRecord Entry(long total = 1) => new()
    {
        Total = total,
        PaymentId = CrmTestData.PaymentId,
        ReceiptId = Guid.NewGuid(),
        ReceiptNumber = "R-2026-27/0007",
        StudentName = "Ananya Iyer",
        Kind = "fee",
        Description = "Course fee, instalment 2",
        Amount = 32500m,
        Taxable = 27542.37m,
        Cgst = 2478.81m,
        Sgst = 2478.82m,
        Igst = 0m,
        Mode = "online",
        Method = "UPI",
        Reference = "pay_Nx1",
        Status = PaymentStatuses.Paid,
        PaidOn = new DateOnly(2026, 12, 3),
    };

    private void LedgerHas(params LedgerRecord[] rows)
    {
        IReadOnlyList<LedgerRecord> list = rows;
        _fees.ListLedgerAsync(TestData.TenantId, Arg.Any<LedgerFilter>(), Arg.Any<CancellationToken>()).Returns(list);
    }

    // ================================================================== The ledger

    [Fact]
    public async Task Reading_the_ledger_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).LedgerAsync(new LedgerQuery(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task With_no_dates_the_ledger_shows_this_month_up_to_today()
    {
        LedgerHas();

        await Service().LedgerAsync(new LedgerQuery(), CancellationToken.None);

        await _fees.Received(1).ListLedgerAsync(
            TestData.TenantId,
            Arg.Is<LedgerFilter>(filter =>
                filter.From == new DateOnly(2026, 12, 1) && filter.To == new DateOnly(2026, 12, 5) && filter.Offset == 0 && filter.Limit == 20),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task With_only_a_last_day_the_ledger_starts_on_the_first_of_that_month()
    {
        LedgerHas();

        await Service().LedgerAsync(new LedgerQuery { To = new DateOnly(2026, 3, 15) }, CancellationToken.None);

        await _fees.Received(1).ListLedgerAsync(
            TestData.TenantId,
            Arg.Is<LedgerFilter>(filter => filter.From == new DateOnly(2026, 3, 1) && filter.To == new DateOnly(2026, 3, 15)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_first_day_after_the_last_day_is_refused()
    {
        var result = await Service().LedgerAsync(
            new LedgerQuery { From = new DateOnly(2026, 12, 10), To = new DateOnly(2026, 12, 1) },
            CancellationToken.None);

        Assert.Contains("from", result.Error.Details!.Keys);
        await _fees.DidNotReceiveWithAnyArgs().ListLedgerAsync(default, default!, default);
    }

    [Fact]
    public async Task The_filters_keep_only_the_values_the_screen_offers()
    {
        LedgerHas();

        await Service().LedgerAsync(
            new LedgerQuery { Kind = "gift", Status = "created", Search = "  ananya " },
            CancellationToken.None);

        await _fees.Received(1).ListLedgerAsync(
            TestData.TenantId,
            Arg.Is<LedgerFilter>(filter => filter.Kind == null && filter.Status == null && filter.Search == "ananya"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Known_filters_are_passed_on()
    {
        LedgerHas();

        await Service().LedgerAsync(new LedgerQuery { Kind = "series", Status = "refunded", Page = 2, PageSize = 50 }, CancellationToken.None);

        await _fees.Received(1).ListLedgerAsync(
            TestData.TenantId,
            Arg.Is<LedgerFilter>(filter => filter.Kind == "series" && filter.Status == "refunded" && filter.Offset == 50 && filter.Limit == 50),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_ledger_page_carries_the_rows_and_the_total()
    {
        LedgerHas(Entry(total: 37), Entry(total: 37));

        var result = await Service().LedgerAsync(new LedgerQuery(), CancellationToken.None);

        Assert.Equal(2, result.Value.Items.Count);
        Assert.Equal(37, result.Value.Total);
        Assert.Equal(1, result.Value.Page);
        Assert.Equal(20, result.Value.PageSize);
        Assert.Equal("R-2026-27/0007", result.Value.Items[0].ReceiptNumber);
        Assert.Equal(27542.37m, result.Value.Items[0].Taxable);
    }

    // ---- The CSV ----

    [Fact]
    public async Task The_ledger_export_has_a_row_for_every_entry_with_money_to_the_paisa()
    {
        LedgerHas(Entry());

        var result = await Service().ExportLedgerAsync(new LedgerQuery { Page = 3, PageSize = 5 }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var lines = result.Value.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Equal(
            "Date,Receipt,Credit note,Student,For,Description,Amount,Taxable value,CGST,SGST,IGST,Mode,Method,Reference,Status,Recorded by",
            lines[0]);
        Assert.Equal(
            "2026-12-03,R-2026-27/0007,,Ananya Iyer,fee,\"Course fee, instalment 2\",32500.00,27542.37,2478.81,2478.82,0.00,online,UPI,pay_Nx1,paid,",
            lines[1]);

        // Every row, not one page.
        await _fees.Received(1).ListLedgerAsync(TestData.TenantId, Arg.Is<LedgerFilter>(filter => filter.Offset == 0 && filter.Limit == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Exporting_with_a_wrong_window_is_refused()
    {
        var result = await Service().ExportLedgerAsync(
            new LedgerQuery { From = new DateOnly(2026, 12, 10), To = new DateOnly(2026, 12, 1) },
            CancellationToken.None);

        Assert.Contains("from", result.Error.Details!.Keys);
    }

    // ---- Receipts ----

    [Fact]
    public async Task A_receipt_is_read_for_any_student()
    {
        var id = Guid.NewGuid();
        _fees.GetReceiptAsync(TestData.TenantId, id, null, CancellationToken.None).Returns(new ReceiptRecord
        {
            Id = id,
            PaymentId = CrmTestData.PaymentId,
            DocType = ReceiptTypes.TaxInvoice,
            Number = "R-2026-27/0007",
            IssuedOn = new DateOnly(2026, 12, 3),
            StudentId = CrmTestData.StudentId,
            StudentName = "Ananya Iyer",
            Description = "Course fee, instalment 2",
            Total = 32500m,
            Taxable = 27542.37m,
            GstRate = 18m,
            Cgst = 2478.81m,
            Sgst = 2478.82m,
            PlaceOfSupply = "08",
            SellerName = "Kota Classes Pvt Ltd",
            SellerGstin = "08ABCDE1234F1Z5",
            SellerAddress = "1 Main Rd, Kota",
            SellerStateCode = "08",
            SacCode = "999293",
            Mode = "online",
        });

        var result = await Service().GetReceiptAsync(id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("tax-invoice", result.Value.DocType);
        Assert.Equal("Kota Classes Pvt Ltd", result.Value.Seller.Name);
        Assert.Equal("08ABCDE1234F1Z5", result.Value.Seller.Gstin);
        Assert.Equal(32500m, result.Value.Total);
    }

    [Fact]
    public async Task A_receipt_that_does_not_exist_is_not_found()
    {
        var id = Guid.NewGuid();
        _fees.GetReceiptAsync(TestData.TenantId, id, null, CancellationToken.None).Returns(Task.FromResult<ReceiptRecord?>(null));

        var result = await Service().GetReceiptAsync(id, CancellationToken.None);

        Assert.Equal("RECEIPT_NOT_FOUND", result.Error.Code);
    }

    // ---- GST summary ----

    [Fact]
    public async Task With_no_dates_the_gst_summary_runs_from_the_start_of_the_financial_year_to_today()
    {
        IReadOnlyList<GstSummaryRecord> none = [];
        _fees.GetGstSummaryAsync(TestData.TenantId, new DateOnly(2026, 4, 1), new DateOnly(2026, 12, 5), Arg.Any<CancellationToken>()).Returns(none);

        var result = await Service().GstSummaryAsync(null, null, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new DateOnly(2026, 4, 1), result.Value.From);
        Assert.Equal(new DateOnly(2026, 12, 5), result.Value.To);
    }

    [Theory]
    [InlineData(2027, 2, 10, 2026, 4, 1)]
    [InlineData(2026, 3, 31, 2025, 4, 1)]
    [InlineData(2026, 4, 1, 2026, 4, 1)]
    public async Task The_financial_year_follows_the_last_day(int year, int month, int day, int fromYear, int fromMonth, int fromDay)
    {
        IReadOnlyList<GstSummaryRecord> none = [];
        _fees.GetGstSummaryAsync(TestData.TenantId, Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(none);

        var result = await Service().GstSummaryAsync(null, new DateOnly(year, month, day), CancellationToken.None);

        Assert.Equal(new DateOnly(fromYear, fromMonth, fromDay), result.Value.From);
    }

    [Fact]
    public async Task The_gst_summary_has_a_row_for_each_month_and_kind_of_document()
    {
        IReadOnlyList<GstSummaryRecord> rows =
        [
            new GstSummaryRecord { Month = "2026-11", DocType = "tax-invoice", Documents = 14, Taxable = 400000m, Cgst = 36000m, Sgst = 36000m, Igst = 0m, Total = 472000m },
            new GstSummaryRecord { Month = "2026-11", DocType = "credit-note", Documents = 1, Taxable = -8474.58m, Cgst = -762.71m, Sgst = -762.71m, Igst = 0m, Total = -10000m },
        ];
        _fees.GetGstSummaryAsync(TestData.TenantId, Arg.Any<DateOnly>(), Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(rows);

        var result = await Service().GstSummaryAsync(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), CancellationToken.None);

        Assert.Equal(2, result.Value.Rows.Count);
        Assert.Equal("tax-invoice", result.Value.Rows[0].DocType);
        Assert.Equal(14, result.Value.Rows[0].Documents);
        Assert.Equal(-10000m, result.Value.Rows[1].Total);
    }

    [Fact]
    public async Task A_gst_period_that_ends_before_it_starts_is_refused()
    {
        var result = await Service().GstSummaryAsync(new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 1), CancellationToken.None);

        Assert.Contains("from", result.Error.Details!.Keys);
        await _fees.DidNotReceiveWithAnyArgs().GetGstSummaryAsync(default, default, default, default);
    }

    [Fact]
    public async Task A_gst_period_longer_than_three_years_is_refused()
    {
        var result = await Service().GstSummaryAsync(new DateOnly(2022, 1, 1), new DateOnly(2026, 12, 1), CancellationToken.None);

        Assert.Contains("from", result.Error.Details!.Keys);
    }

    // ================================================================== Refunds

    private void PaymentIs(PaymentLookupRecord? payment) =>
        _payments.FindAsync(TestData.TenantId, CrmTestData.PaymentId, null, null, CancellationToken.None).Returns(Task.FromResult(payment));

    [Fact]
    public async Task Refunding_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).RefundAsync(CrmTestData.PaymentId, new RefundRequest(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task A_refund_reason_that_is_too_long_is_refused()
    {
        var result = await Service().RefundAsync(CrmTestData.PaymentId, new RefundRequest { Reason = new string('x', 301) }, CancellationToken.None);

        Assert.Contains("reason", result.Error.Details!.Keys);
        await _payments.DidNotReceiveWithAnyArgs().FindAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task A_payment_that_does_not_exist_cannot_be_refunded()
    {
        PaymentIs(null);

        var result = await Service().RefundAsync(CrmTestData.PaymentId, new RefundRequest(), CancellationToken.None);

        Assert.Equal("PAYMENT_NOT_FOUND", result.Error.Code);
    }

    [Theory]
    [InlineData(PaymentStatuses.Created)]
    [InlineData(PaymentStatuses.Failed)]
    [InlineData(PaymentStatuses.Abandoned)]
    [InlineData(PaymentStatuses.Refunded)]
    public async Task Only_a_payment_that_was_paid_can_be_refunded(string status)
    {
        PaymentIs(CrmTestData.PaymentRow(status: status, razorpayPaymentId: "pay_Nx1"));

        var result = await Service().RefundAsync(CrmTestData.PaymentId, new RefundRequest(), CancellationToken.None);

        Assert.Equal("PAYMENT_NOT_REFUNDABLE", result.Error.Code);
        await _gateway.DidNotReceiveWithAnyArgs().RefundAsync(default!, default!, default, default!, default);
        await _payments.DidNotReceiveWithAnyArgs().RefundAsync(default, default, default, default, default, default);
    }

    [Fact]
    public async Task A_cash_payment_is_refunded_in_the_books_only()
    {
        PaymentIs(CrmTestData.PaymentRow(status: PaymentStatuses.Paid, kind: PaymentKinds.Fee, mode: "cash"));
        _payments.RefundAsync(TestData.TenantId, CrmTestData.PaymentId, TestData.AdminId, "Student left the city", null, CancellationToken.None)
            .Returns(new RefundRecord { Code = "ok", CreditNoteNumber = "CN-2026-27/0001" });

        var result = await Service().RefundAsync(CrmTestData.PaymentId, new RefundRequest { Reason = " Student left the city " }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("CN-2026-27/0001", result.Value.CreditNoteNumber);
        await _gateway.DidNotReceiveWithAnyArgs().RefundAsync(default!, default!, default, default!, default);
    }

    [Fact]
    public async Task An_online_payment_is_refunded_at_razorpay_first_and_then_in_the_books()
    {
        PaymentIs(CrmTestData.PaymentRow(status: PaymentStatuses.Paid, amount: 1180m, razorpayPaymentId: "pay_Nx1"));
        _payments.GetSettingsAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<PaymentSettingsRecord?>(CrmTestData.PaymentSettings()));
        _gateway.RefundAsync(Arg.Any<RazorpayCredentials>(), "pay_Nx1", 118000L, "Student left the city", Arg.Any<CancellationToken>())
            .Returns(Result<RazorpayRefund>.Success(new RazorpayRefund("rfnd_1")));
        _payments.RefundAsync(TestData.TenantId, CrmTestData.PaymentId, TestData.AdminId, "Student left the city", "rfnd_1", CancellationToken.None)
            .Returns(new RefundRecord { Code = "ok", CreditNoteNumber = "CN-2026-27/0002" });

        var result = await Service().RefundAsync(CrmTestData.PaymentId, new RefundRequest { Reason = "Student left the city" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("CN-2026-27/0002", result.Value.CreditNoteNumber);
        await _gateway.Received(1).RefundAsync(
            Arg.Is<RazorpayCredentials>(keys => keys.KeyId == CrmTestData.KeyId && keys.KeySecret == CrmTestData.KeySecret),
            "pay_Nx1",
            118000L,
            "Student left the city",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_refund_with_no_reason_is_sent_to_razorpay_with_a_plain_one()
    {
        PaymentIs(CrmTestData.PaymentRow(status: PaymentStatuses.Paid, amount: 1180m, razorpayPaymentId: "pay_Nx1"));
        _payments.GetSettingsAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<PaymentSettingsRecord?>(CrmTestData.PaymentSettings()));
        _gateway.RefundAsync(Arg.Any<RazorpayCredentials>(), "pay_Nx1", 118000L, "Refund", Arg.Any<CancellationToken>())
            .Returns(Result<RazorpayRefund>.Success(new RazorpayRefund("rfnd_1")));
        _payments.RefundAsync(TestData.TenantId, CrmTestData.PaymentId, TestData.AdminId, null, "rfnd_1", CancellationToken.None)
            .Returns(new RefundRecord { Code = "ok", CreditNoteNumber = "CN-2026-27/0003" });

        var result = await Service().RefundAsync(CrmTestData.PaymentId, new RefundRequest(), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task When_razorpay_refuses_the_refund_the_books_are_left_alone()
    {
        PaymentIs(CrmTestData.PaymentRow(status: PaymentStatuses.Paid, razorpayPaymentId: "pay_Nx1"));
        _payments.GetSettingsAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(Task.FromResult<PaymentSettingsRecord?>(CrmTestData.PaymentSettings()));
        _gateway.RefundAsync(Arg.Any<RazorpayCredentials>(), Arg.Any<string>(), Arg.Any<long>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result<RazorpayRefund>.Failure(Errors.GatewayFailed("The payment has already been fully refunded.")));

        var result = await Service().RefundAsync(CrmTestData.PaymentId, new RefundRequest(), CancellationToken.None);

        Assert.Equal("PAYMENT_GATEWAY_ERROR", result.Error.Code);
        await _payments.DidNotReceiveWithAnyArgs().RefundAsync(default, default, default, default, default, default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_online_refund_needs_the_keys_and_the_razorpay_payment(bool hasSettings)
    {
        PaymentIs(CrmTestData.PaymentRow(status: PaymentStatuses.Paid, razorpayPaymentId: hasSettings ? null : "pay_Nx1"));
        _payments.GetSettingsAsync(TestData.TenantId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<PaymentSettingsRecord?>(hasSettings ? CrmTestData.PaymentSettings() : null));

        var result = await Service().RefundAsync(CrmTestData.PaymentId, new RefundRequest(), CancellationToken.None);

        Assert.Equal("PAYMENTS_NOT_ENABLED", result.Error.Code);
        await _gateway.DidNotReceiveWithAnyArgs().RefundAsync(default!, default!, default, default!, default);
    }

    [Theory]
    [InlineData("not_found", "PAYMENT_NOT_FOUND")]
    [InlineData("not_paid", "PAYMENT_NOT_REFUNDABLE")]
    [InlineData("already_refunded", "PAYMENT_NOT_REFUNDABLE")]
    public async Task A_refund_the_database_refuses_says_why(string code, string error)
    {
        PaymentIs(CrmTestData.PaymentRow(status: PaymentStatuses.Paid, kind: PaymentKinds.Fee, mode: "cash"));
        _payments.RefundAsync(TestData.TenantId, CrmTestData.PaymentId, TestData.AdminId, null, null, CancellationToken.None).Returns(new RefundRecord { Code = code });

        var result = await Service().RefundAsync(CrmTestData.PaymentId, new RefundRequest(), CancellationToken.None);

        Assert.Equal(error, result.Error.Code);
    }

    [Fact]
    public async Task An_answer_the_service_does_not_know_is_a_bug_and_throws()
    {
        PaymentIs(CrmTestData.PaymentRow(status: PaymentStatuses.Paid, kind: PaymentKinds.Fee, mode: "cash"));
        _payments.RefundAsync(TestData.TenantId, CrmTestData.PaymentId, TestData.AdminId, null, null, CancellationToken.None).Returns(new RefundRecord { Code = "surprise" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().RefundAsync(CrmTestData.PaymentId, new RefundRequest(), CancellationToken.None));
    }
}
