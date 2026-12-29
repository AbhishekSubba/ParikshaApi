using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Tests;

public sealed class FeeServiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 5);

    private readonly IFeeRepository _fees = Substitute.For<IFeeRepository>();
    private readonly IBatchRepository _batches = Substitute.For<IBatchRepository>();
    private readonly FakeClock _clock = new();

    private FeeService Service(bool withTenant = true) => new(
        _fees,
        _batches,
        CrmTestData.SignedIn(TestData.AdminId, withTenant ? TestData.TenantId : null, Roles.Accounts),
        _clock,
        new RecordPaymentRequestValidator());

    private void RowsAre(params FeeRowRecord[] rows)
    {
        IReadOnlyList<FeeRowRecord> list = rows;
        _fees.ListAsync(TestData.TenantId, Arg.Any<FeeFilter>(), Arg.Any<CancellationToken>()).Returns(list);
    }

    private void SummaryAndBatches()
    {
        _fees.GetSummaryAsync(TestData.TenantId, Today, Arg.Any<CancellationToken>()).Returns(new FeeSummaryRecord
        {
            StudentsOnPlans = 12,
            CollectedThisMonth = 250000m,
            PaymentsThisMonth = 9,
            DueThisWeek = 80000m,
            DueThisWeekStudents = 3,
            Overdue = 45000m,
            OverdueStudents = 2,
            TotalBalance = 900000m,
        });
        IReadOnlyList<BatchRecord> batches = [new BatchRecord { Id = CrmTestData.BatchId, Name = "JEE 2027 · Kota" }];
        _batches.ListAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(batches);
    }

    // ---- The students table ----

    [Fact]
    public async Task Listing_fees_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).ListAsync(new FeeQuery(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task The_fee_page_carries_the_rows_the_totals_and_the_batches_to_filter_by()
    {
        RowsAre(CrmTestData.FeeRow(), CrmTestData.FeeRow(studentId: Guid.NewGuid()));
        SummaryAndBatches();

        var result = await Service().ListAsync(new FeeQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var page = result.Value;
        Assert.Equal(2, page.Items.Count);
        Assert.Equal(1, page.Total);
        Assert.Equal(1, page.Page);
        Assert.Equal(20, page.PageSize);
        Assert.Equal(12, page.Summary.StudentsOnPlans);
        Assert.Equal(45000m, page.Summary.Overdue);
        var batch = Assert.Single(page.Batches);
        Assert.Equal("JEE 2027 · Kota", batch.Name);

        var first = page.Items[0];
        Assert.Equal("Ananya Iyer", first.StudentName);
        Assert.Equal(65000m, first.Balance);
        Assert.Equal(2, first.Next?.No);
        Assert.Equal(new DateOnly(2027, 1, 15), first.Next?.DueOn);
    }

    [Fact]
    public async Task An_empty_page_has_a_total_of_zero()
    {
        RowsAre();
        SummaryAndBatches();

        var result = await Service().ListAsync(new FeeQuery(), CancellationToken.None);

        Assert.Empty(result.Value.Items);
        Assert.Equal(0, result.Value.Total);
    }

    [Fact]
    public async Task The_filters_are_cleaned_and_the_status_is_worked_out_for_the_indian_date()
    {
        RowsAre();
        SummaryAndBatches();

        await Service().ListAsync(
            new FeeQuery { Status = "bogus", Search = "  ananya ", BatchId = CrmTestData.BatchId, Page = 3, PageSize = 500 },
            CancellationToken.None);

        await _fees.Received(1).ListAsync(
            TestData.TenantId,
            Arg.Is<FeeFilter>(filter =>
                filter.Status == null && filter.Search == "ananya" && filter.BatchId == CrmTestData.BatchId
                && filter.Today == Today && filter.Offset == 200 && filter.Limit == 100),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_known_status_is_passed_on()
    {
        RowsAre();
        SummaryAndBatches();

        await Service().ListAsync(new FeeQuery { Status = "overdue" }, CancellationToken.None);

        await _fees.Received(1).ListAsync(TestData.TenantId, Arg.Is<FeeFilter>(filter => filter.Status == "overdue"), Arg.Any<CancellationToken>());
    }

    // ---- The CSV ----

    [Fact]
    public async Task The_export_has_every_row_with_the_columns_of_the_screen()
    {
        var paidUp = new FeeRowRecord
        {
            Total = 2,
            StudentId = Guid.NewGuid(),
            StudentName = "Iyer, Karthik",
            BatchName = null,
            TotalFee = 50000m,
            Paid = 50000m,
            Balance = 0m,
            Status = FeeStatuses.PaidInFull,
        };
        RowsAre(CrmTestData.FeeRow(), paidUp);

        var result = await Service().ExportAsync(new FeeQuery { Page = 4, PageSize = 5 }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var lines = result.Value.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);
        Assert.Equal("Student,Batch,Total fee,Paid,Balance,Next instalment,Due on,Status", lines[0]);
        Assert.Equal("Ananya Iyer,JEE 2027 · Kota,108000,43000,65000,32500,2027-01-15,on-track", lines[1]);
        Assert.Equal("\"Iyer, Karthik\",,50000,50000,0,,,paid-in-full", lines[2]);

        // The export is every row, not one page of them.
        await _fees.Received(1).ListAsync(TestData.TenantId, Arg.Is<FeeFilter>(filter => filter.Offset == 0 && filter.Limit == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Exporting_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).ExportAsync(new FeeQuery(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    // ---- One student's plan ----

    private void PlanIs(FeeRowRecord row)
    {
        _fees.ListAsync(TestData.TenantId, Arg.Is<FeeFilter>(filter => filter.StudentId == row.StudentId), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<FeeRowRecord>>([row]));
        _fees.ListInstalmentsAsync(TestData.TenantId, row.StudentId, Today, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<InstalmentRecord>>(
            [
                new InstalmentRecord { No = 1, Amount = 43000m, PaidAmount = 43000m, DueOn = new DateOnly(2026, 12, 1), PaidOn = new DateOnly(2026, 12, 1), Status = "paid", ReceiptNumbers = ["R-2026-27/0001"] },
                new InstalmentRecord { No = 2, Amount = 32500m, PaidAmount = 0m, DueOn = new DateOnly(2027, 1, 15), Status = "upcoming" },
            ]));
        _fees.ListPaymentsAsync(TestData.TenantId, row.StudentId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<FeePaymentRecord>>(
            [
                new FeePaymentRecord { PaymentId = CrmTestData.PaymentId, ReceiptNumber = "R-2026-27/0001", Amount = 43000m, PaidOn = new DateOnly(2026, 12, 1), Mode = "cash", RecordedBy = "Meera Joshi", Status = PaymentStatuses.Paid },
            ]));
    }

    [Fact]
    public async Task A_student_without_a_plan_has_no_fee_plan()
    {
        RowsAre();

        var result = await Service().GetPlanAsync(CrmTestData.StudentId, CancellationToken.None);

        Assert.Equal("FEE_PLAN_NOT_FOUND", result.Error.Code);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    [Fact]
    public async Task A_plan_shows_each_instalment_with_its_receipts_and_each_payment()
    {
        PlanIs(CrmTestData.FeeRow());

        var result = await Service().GetPlanAsync(CrmTestData.StudentId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var plan = result.Value;
        Assert.Equal(2, plan.Instalments.Count);
        Assert.Equal("R-2026-27/0001", Assert.Single(plan.Instalments[0].ReceiptNos));
        Assert.Null(plan.Instalments[1].PaidOn);
        var payment = Assert.Single(plan.Payments);
        Assert.Equal("cash", payment.Mode);
        Assert.Equal("Meera Joshi", payment.RecordedBy);
    }

    // ---- Writing a payment down ----

    private static RecordPaymentRequest Cash(decimal amount = 25000m, DateOnly? paidOn = null) =>
        new() { Amount = amount, Mode = "cash", PaidOn = paidOn ?? Today };

    [Fact]
    public async Task Recording_without_an_institute_is_refused()
    {
        var result = await Service(withTenant: false).RecordPaymentAsync(CrmTestData.StudentId, Cash(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task A_payment_that_fails_the_form_rules_is_not_written()
    {
        var result = await Service().RecordPaymentAsync(CrmTestData.StudentId, Cash(0m), CancellationToken.None);

        Assert.Contains("amount", result.Error.Details!.Keys);
        await _fees.DidNotReceiveWithAnyArgs().RecordAsync(default, default!, default);
    }

    [Fact]
    public async Task A_payment_dated_tomorrow_is_refused()
    {
        var result = await Service().RecordPaymentAsync(CrmTestData.StudentId, Cash(paidOn: Today.AddDays(1)), CancellationToken.None);

        Assert.Contains("paidOn", result.Error.Details!.Keys);
        await _fees.DidNotReceiveWithAnyArgs().RecordAsync(default, default!, default);
    }

    [Fact]
    public async Task A_payment_dated_more_than_a_year_back_is_refused()
    {
        var result = await Service().RecordPaymentAsync(CrmTestData.StudentId, Cash(paidOn: Today.AddDays(-367)), CancellationToken.None);

        Assert.Contains("paidOn", result.Error.Details!.Keys);
        await _fees.DidNotReceiveWithAnyArgs().RecordAsync(default, default!, default);
    }

    [Fact]
    public async Task A_payment_exactly_a_year_back_is_still_allowed()
    {
        _fees.RecordAsync(TestData.TenantId, Arg.Any<RecordedPayment>(), Arg.Any<CancellationToken>()).Returns(new FeeRecordResult { Code = "ok" });
        PlanIs(CrmTestData.FeeRow());

        var result = await Service().RecordPaymentAsync(CrmTestData.StudentId, Cash(paidOn: Today.AddDays(-366)), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task A_cash_payment_is_written_with_who_took_it_and_the_plan_is_read_back()
    {
        RecordedPayment? written = null;
        _fees.RecordAsync(TestData.TenantId, Arg.Do<RecordedPayment>(payment => written = payment), Arg.Any<CancellationToken>())
            .Returns(new FeeRecordResult { Code = "ok", ReceiptNumber = "R-2026-27/0002" });
        PlanIs(CrmTestData.FeeRow());

        var result = await Service().RecordPaymentAsync(CrmTestData.StudentId, Cash() with { Reference = "   " }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(CrmTestData.StudentId, result.Value.StudentId);
        Assert.NotNull(written);
        Assert.Equal(CrmTestData.StudentId, written.StudentId);
        Assert.Equal(TestData.AdminId, written.ActorId);
        Assert.Equal(25000m, written.Amount);
        Assert.Equal("cash", written.Mode);
        Assert.Equal(Today, written.PaidOn);
        Assert.Null(written.Reference);
        Assert.NotEqual(Guid.Empty, written.Id);
    }

    [Fact]
    public async Task A_cheque_keeps_its_number()
    {
        RecordedPayment? written = null;
        _fees.RecordAsync(TestData.TenantId, Arg.Do<RecordedPayment>(payment => written = payment), Arg.Any<CancellationToken>())
            .Returns(new FeeRecordResult { Code = "ok" });
        PlanIs(CrmTestData.FeeRow());

        await Service().RecordPaymentAsync(CrmTestData.StudentId, Cash() with { Mode = " cheque ", Reference = " 004512 " }, CancellationToken.None);

        Assert.Equal("cheque", written!.Mode);
        Assert.Equal("004512", written.Reference);
    }

    [Fact]
    public async Task A_student_without_a_plan_cannot_be_paid_into()
    {
        _fees.RecordAsync(TestData.TenantId, Arg.Any<RecordedPayment>(), Arg.Any<CancellationToken>()).Returns(new FeeRecordResult { Code = "plan_not_found" });

        var result = await Service().RecordPaymentAsync(CrmTestData.StudentId, Cash(), CancellationToken.None);

        Assert.Equal("FEE_PLAN_NOT_FOUND", result.Error.Code);
    }

    [Fact]
    public async Task More_than_the_balance_is_refused_and_names_the_balance()
    {
        _fees.RecordAsync(TestData.TenantId, Arg.Any<RecordedPayment>(), Arg.Any<CancellationToken>())
            .Returns(new FeeRecordResult { Code = "exceeds_balance", Balance = 65000m });

        var result = await Service().RecordPaymentAsync(CrmTestData.StudentId, Cash(70000m), CancellationToken.None);

        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("amount", result.Error.Details!.Keys);
        Assert.Contains("more than the balance", result.Error.Details["amount"][0]);
        Assert.Contains("65", result.Error.Details["amount"][0]);
    }

    [Fact]
    public async Task An_answer_the_service_does_not_know_is_a_bug_and_throws()
    {
        _fees.RecordAsync(TestData.TenantId, Arg.Any<RecordedPayment>(), Arg.Any<CancellationToken>()).Returns(new FeeRecordResult { Code = "surprise" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().RecordPaymentAsync(CrmTestData.StudentId, Cash(), CancellationToken.None));
    }
}
