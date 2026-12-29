using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Reports;

namespace Pariksha.Application.Tests;

public sealed class ReportServiceTests
{
    private const string StudentsCsv = "Name,Email,Tests taken\nAarav Sharma,aarav@example.com,4\n\"Diya, Mehta\",diya@example.com,2\n";

    private readonly IStudentAdminService _students = Substitute.For<IStudentAdminService>();
    private readonly IFeeService _fees = Substitute.For<IFeeService>();
    private readonly IAccountingService _accounting = Substitute.For<IAccountingService>();
    private readonly ILeadService _leads = Substitute.For<ILeadService>();
    private readonly IPaymentService _payments = Substitute.For<IPaymentService>();
    private readonly IReceiptPdfRenderer _pdf = Substitute.For<IReceiptPdfRenderer>();
    private readonly IReportWorkbook _workbook = Substitute.For<IReportWorkbook>();
    private readonly FakeClock _clock = new();

    private readonly byte[] _xlsx = [80, 75, 3, 4];
    private readonly byte[] _pdfBytes = [37, 80, 68, 70];

    public ReportServiceTests()
    {
        _workbook.Write(Arg.Any<string>(), Arg.Any<IReadOnlyList<IReadOnlyList<string>>>(), Arg.Any<IReadOnlyCollection<string>>()).Returns(_xlsx);
        _pdf.Render(Arg.Any<ReceiptDto>()).Returns(_pdfBytes);
    }

    private ReportService Service(string role, bool withTenant = true) => new(
        _students,
        _fees,
        _accounting,
        _leads,
        _payments,
        _pdf,
        _workbook,
        CrmTestData.SignedIn(TestData.AdminId, withTenant ? TestData.TenantId : null, role),
        _clock,
        new ReportQueryValidator());

    private static ReceiptDto Receipt(string number = "RCT/2026-27/0001") => new()
    {
        Id = CrmTestData.PaymentId,
        DocType = "receipt",
        Number = number,
        IssuedOn = new DateOnly(2026, 12, 5),
        StudentName = "Aarav Sharma",
        Description = "Instalment 2 of 4",
        Total = 25000m,
        Mode = "cash",
        Seller = new ReceiptSellerDto { Name = "Pariksha Demo Institute", Address = "12 MG Road, Pune", StateCode = "27", SacCode = "999293" },
    };

    // ---- The list ----

    [Theory]
    [InlineData(Roles.InstituteAdmin, new[] { "students", "leads", "fee-dues", "payments", "gst-summary" })]
    [InlineData(Roles.Accounts, new[] { "students", "fee-dues", "payments", "gst-summary" })]
    [InlineData(Roles.Counsellor, new[] { "students", "leads" })]
    [InlineData(Roles.Teacher, new[] { "students" })]
    public void A_person_sees_the_reports_their_role_may_run(string role, string[] expected)
    {
        var result = Service(role).List();

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value.Select(report => report.Type));
    }

    [Fact]
    public void The_list_says_which_filters_each_report_uses()
    {
        var payments = Service(Roles.Accounts).List().Value.Single(report => report.Type == "payments");

        Assert.Equal("Payments (ledger)", payments.Title);
        Assert.Equal(new[] { "from", "to", "status", "search" }, payments.Filters);
    }

    [Fact]
    public void Staff_without_an_institute_get_no_list()
    {
        var result = Service(Roles.InstituteAdmin, withTenant: false).List();

        Assert.True(result.IsFailure);
        Assert.Equal(Errors.TenantRequired.Code, result.Error.Code);
    }

    // ---- Excel reports ----

    [Fact]
    public async Task The_students_report_is_the_students_export_as_an_excel_file()
    {
        _students.ExportAsync(Arg.Any<StudentQuery>(), Arg.Any<CancellationToken>()).Returns(Result<string>.Success(StudentsCsv));

        var result = await Service(Roles.Teacher).BuildAsync(
            "students",
            new ReportQuery { BatchId = CrmTestData.BatchId, Status = " active ", Search = " Aarav " },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("students-2026-12-05.xlsx", result.Value.FileName);
        Assert.Equal(GeneratedFile.ExcelType, result.Value.ContentType);
        Assert.Equal(_xlsx, result.Value.Bytes);
        await _students.Received(1).ExportAsync(
            Arg.Is<StudentQuery>(query => query.BatchId == CrmTestData.BatchId && query.Status == "active" && query.Search == "Aarav"),
            Arg.Any<CancellationToken>());
        _workbook.Received(1).Write(
            "Students",
            Arg.Is<IReadOnlyList<IReadOnlyList<string>>>(rows =>
                rows.Count == 3 && rows[0][0] == "Name" && rows[1][0] == "Aarav Sharma" && rows[2][0] == "Diya, Mehta" && rows[2][2] == "2"),
            Arg.Is<IReadOnlyCollection<string>>(columns => columns.Contains("Tests taken")));
    }

    [Fact]
    public async Task The_fee_dues_report_uses_the_batch_and_status()
    {
        _fees.ExportAsync(Arg.Any<FeeQuery>(), Arg.Any<CancellationToken>()).Returns(Result<string>.Success("Student,Balance\nAarav,5000\n"));

        var result = await Service(Roles.Accounts).BuildAsync(
            "fee-dues",
            new ReportQuery { BatchId = CrmTestData.BatchId, Status = "overdue" },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("fee-dues-2026-12-05.xlsx", result.Value.FileName);
        await _fees.Received(1).ExportAsync(
            Arg.Is<FeeQuery>(query => query.BatchId == CrmTestData.BatchId && query.Status == "overdue" && query.Search == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_payments_report_uses_the_period()
    {
        _accounting.ExportLedgerAsync(Arg.Any<LedgerQuery>(), Arg.Any<CancellationToken>()).Returns(Result<string>.Success("Date,Amount\n2026-12-01,1000\n"));

        var result = await Service(Roles.Accounts).BuildAsync(
            "payments",
            new ReportQuery { From = new DateOnly(2026, 12, 1), To = new DateOnly(2026, 12, 5) },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _accounting.Received(1).ExportLedgerAsync(
            Arg.Is<LedgerQuery>(query => query.From == new DateOnly(2026, 12, 1) && query.To == new DateOnly(2026, 12, 5)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task The_gst_summary_is_written_with_two_decimals()
    {
        _accounting.GstSummaryAsync(Arg.Any<DateOnly?>(), Arg.Any<DateOnly?>(), Arg.Any<CancellationToken>()).Returns(Result<GstSummaryDto>.Success(
            new GstSummaryDto
            {
                From = new DateOnly(2026, 4, 1),
                To = new DateOnly(2026, 12, 5),
                Rows =
                [
                    new GstSummaryRowDto { Month = "2026-12", DocType = "tax-invoice", Documents = 3, Taxable = 1000m, Cgst = 90m, Sgst = 90m, Igst = 0m, Total = 1180m },
                ],
            }));

        var result = await Service(Roles.InstituteAdmin).BuildAsync("gst-summary", new ReportQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _workbook.Received(1).Write(
            "GST summary",
            Arg.Is<IReadOnlyList<IReadOnlyList<string>>>(rows =>
                rows.Count == 2
                && rows[0][3] == "Taxable value"
                && rows[1][0] == "2026-12"
                && rows[1][2] == "3"
                && rows[1][3] == "1000.00"
                && rows[1][4] == "90.00"
                && rows[1][6] == "0.00"
                && rows[1][7] == "1180.00"),
            Arg.Any<IReadOnlyCollection<string>>());
    }

    [Fact]
    public async Task The_leads_report_hides_phone_numbers_and_shows_times_in_india()
    {
        _leads.ListAsync(Arg.Any<LeadQuery>(), Arg.Any<CancellationToken>()).Returns(Result<LeadListDto>.Success(new LeadListDto
        {
            Items =
            [
                new LeadSummaryDto
                {
                    Id = CrmTestData.LeadId,
                    Name = "Riya Kapoor",
                    PhoneMasked = "98•••• 3210",
                    Exam = "jee",
                    Interest = new LeadInterestDto { ProgramId = "jee-main", TargetYear = 2028, Level = "class-11" },
                    Source = "walk-in",
                    Stage = "contacted",
                    Payable = 108000m,
                    CounsellorName = "Kavita Joshi",
                    NextFollowUpAt = new DateTimeOffset(2026, 12, 6, 4, 30, 0, TimeSpan.Zero),
                    CreatedAt = new DateTimeOffset(2026, 12, 1, 18, 45, 0, TimeSpan.Zero),
                },
            ],
        }));

        var result = await Service(Roles.Counsellor).BuildAsync("leads", new ReportQuery { Search = "riya" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _leads.Received(1).ListAsync(Arg.Is<LeadQuery>(query => query.Search == "riya"), Arg.Any<CancellationToken>());
        _workbook.Received(1).Write(
            "Leads",
            Arg.Is<IReadOnlyList<IReadOnlyList<string>>>(rows =>
                rows.Count == 2
                && rows[1][0] == "Riya Kapoor"
                && rows[1][1] == "98•••• 3210"
                && rows[1][4] == "2028"
                && rows[1][8] == "108000.00"
                && rows[1][10] == "2026-12-06 10:00"
                && rows[1][11] == "2026-12-02 00:15"
                && rows[1][12] == string.Empty),
            Arg.Any<IReadOnlyCollection<string>>());
    }

    [Fact]
    public async Task An_unknown_report_is_not_found()
    {
        var result = await Service(Roles.InstituteAdmin).BuildAsync("secrets", new ReportQuery(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("REPORT_NOT_FOUND", result.Error.Code);
    }

    [Theory]
    [InlineData(Roles.Teacher, "payments")]
    [InlineData(Roles.Teacher, "leads")]
    [InlineData(Roles.Counsellor, "fee-dues")]
    [InlineData(Roles.Counsellor, "gst-summary")]
    [InlineData(Roles.Accounts, "leads")]
    [InlineData(Roles.Student, "students")]
    [InlineData(Roles.SuperAdmin, "students")]
    public async Task A_report_needs_the_permission_of_its_screen(string role, string type)
    {
        var result = await Service(role).BuildAsync(type, new ReportQuery(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(Errors.Forbidden.Code, result.Error.Code);
        await _students.DidNotReceiveWithAnyArgs().ExportAsync(default!, default);
        await _accounting.DidNotReceiveWithAnyArgs().ExportLedgerAsync(default!, default);
        _workbook.DidNotReceiveWithAnyArgs().Write(default!, default!, default!);
    }

    [Fact]
    public async Task Staff_without_an_institute_cannot_build_a_report()
    {
        var result = await Service(Roles.InstituteAdmin, withTenant: false).BuildAsync("students", new ReportQuery(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(Errors.TenantRequired.Code, result.Error.Code);
    }

    [Fact]
    public async Task A_last_day_before_the_first_day_is_refused_before_any_work()
    {
        var result = await Service(Roles.Accounts).BuildAsync(
            "payments",
            new ReportQuery { From = new DateOnly(2026, 12, 5), To = new DateOnly(2026, 12, 1) },
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Contains("to", result.Error.Details!.Keys);
        await _accounting.DidNotReceiveWithAnyArgs().ExportLedgerAsync(default!, default);
    }

    [Fact]
    public async Task A_failure_of_the_export_is_passed_on()
    {
        _students.ExportAsync(Arg.Any<StudentQuery>(), Arg.Any<CancellationToken>()).Returns(Result<string>.Failure(Errors.TenantRequired));

        var result = await Service(Roles.InstituteAdmin).BuildAsync("students", new ReportQuery(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(Errors.TenantRequired.Code, result.Error.Code);
        _workbook.DidNotReceiveWithAnyArgs().Write(default!, default!, default!);
    }

    [Fact]
    public async Task A_report_with_too_many_rows_asks_for_a_smaller_one()
    {
        var csv = "Name\n" + string.Join("\n", Enumerable.Repeat("x", ReportService.MaxRows + 1)) + "\n";
        _students.ExportAsync(Arg.Any<StudentQuery>(), Arg.Any<CancellationToken>()).Returns(Result<string>.Success(csv));

        var result = await Service(Roles.InstituteAdmin).BuildAsync("students", new ReportQuery(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("REPORT_TOO_LARGE", result.Error.Code);
        _workbook.DidNotReceiveWithAnyArgs().Write(default!, default!, default!);
    }

    [Fact]
    public async Task A_report_with_exactly_the_most_rows_is_built()
    {
        var csv = "Name\n" + string.Join("\n", Enumerable.Repeat("x", ReportService.MaxRows)) + "\n";
        _students.ExportAsync(Arg.Any<StudentQuery>(), Arg.Any<CancellationToken>()).Returns(Result<string>.Success(csv));

        var result = await Service(Roles.InstituteAdmin).BuildAsync("students", new ReportQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    // ---- PDF receipts ----

    [Fact]
    public async Task A_receipt_is_drawn_as_a_pdf_with_a_safe_file_name()
    {
        var receipt = Receipt();
        _accounting.GetReceiptAsync(receipt.Id, Arg.Any<CancellationToken>()).Returns(Result<ReceiptDto>.Success(receipt));

        var result = await Service(Roles.Accounts).GetReceiptPdfAsync(receipt.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("RCT-2026-27-0001.pdf", result.Value.FileName);
        Assert.Equal(GeneratedFile.PdfType, result.Value.ContentType);
        Assert.Equal(_pdfBytes, result.Value.Bytes);
        _pdf.Received(1).Render(receipt);
    }

    [Fact]
    public async Task A_receipt_that_is_not_found_gives_no_pdf()
    {
        _accounting.GetReceiptAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Result<ReceiptDto>.Failure(Errors.ReceiptNotFound));

        var result = await Service(Roles.Accounts).GetReceiptPdfAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(Errors.ReceiptNotFound.Code, result.Error.Code);
        _pdf.DidNotReceiveWithAnyArgs().Render(default!);
    }

    [Fact]
    public async Task A_student_gets_a_pdf_of_their_own_receipt()
    {
        var receipt = Receipt("CN/2026-27/0003");
        _payments.GetMyReceiptAsync(receipt.Id, Arg.Any<CancellationToken>()).Returns(Result<ReceiptDto>.Success(receipt));

        var result = await Service(Roles.Student).GetMyReceiptPdfAsync(receipt.Id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("CN-2026-27-0003.pdf", result.Value.FileName);
        await _accounting.DidNotReceiveWithAnyArgs().GetReceiptAsync(default, default);
    }

    [Fact]
    public async Task Another_students_receipt_gives_no_pdf()
    {
        _payments.GetMyReceiptAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(Result<ReceiptDto>.Failure(Errors.ReceiptNotFound));

        var result = await Service(Roles.Student).GetMyReceiptPdfAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.True(result.IsFailure);
        _pdf.DidNotReceiveWithAnyArgs().Render(default!);
    }
}

public sealed class ReportQueryValidatorTests
{
    [Fact]
    public void An_empty_query_passes()
    {
        Assert.True(new ReportQueryValidator().Validate(new ReportQuery()).IsValid);
    }

    [Fact]
    public void The_last_day_cannot_be_before_the_first_day()
    {
        var result = new ReportQueryValidator().Validate(new ReportQuery { From = new DateOnly(2026, 12, 5), To = new DateOnly(2026, 12, 4) });

        Assert.Contains(result.Errors, failure => failure.PropertyName == "To");
    }

    [Fact]
    public void Days_outside_this_century_and_long_text_are_refused()
    {
        var validator = new ReportQueryValidator();

        Assert.Contains(validator.Validate(new ReportQuery { From = new DateOnly(1990, 1, 1) }).Errors, failure => failure.PropertyName == "From");
        Assert.Contains(validator.Validate(new ReportQuery { Status = new string('a', 31) }).Errors, failure => failure.PropertyName == "Status");
        Assert.Contains(validator.Validate(new ReportQuery { Search = new string('b', 101) }).Errors, failure => failure.PropertyName == "Search");
    }
}
