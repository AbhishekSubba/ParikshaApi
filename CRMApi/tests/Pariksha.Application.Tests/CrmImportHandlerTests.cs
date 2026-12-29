using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Imports;
using Pariksha.Domain.Catalog;
using Pariksha.Domain.Content;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Tests;

internal static class SheetBuilder
{
    public static SheetData Sheet(params string[][] rows) =>
        new("Sheet1", rows.Select(row => (IReadOnlyList<string>)row).ToList());
}

public sealed class StudentImportHandlerTests
{
    private static readonly string[] Header = ["Name", "Email", "Phone", "City", "Batch"];
    private static readonly ImportContext Context = new(TestData.TenantId, TestData.AdminId);

    private readonly IBatchRepository _batches = Substitute.For<IBatchRepository>();
    private readonly ISubscriptionRepository _subscriptions = Substitute.For<ISubscriptionRepository>();
    private readonly IImportRepository _imports = Substitute.For<IImportRepository>();
    private readonly StudentImportHandler _handler;

    public StudentImportHandlerTests()
    {
        BatchesAre(new BatchRecord { Id = CrmTestData.BatchId, Name = "JEE 2027 · Morning", Seats = 60, SeatsFilled = 10 });
        _subscriptions.FindStudentsByEmailAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<StudentLookup>>([]));
        _handler = new StudentImportHandler(_batches, _subscriptions, _imports);
    }

    private void BatchesAre(params BatchRecord[] batches)
    {
        IReadOnlyList<BatchRecord> list = batches;
        _batches.ListAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(list);
    }

    private static string KeyOf(string email)
    {
        Assert.True(EmailNormalizer.TryNormalize(email, out _, out var key));
        return key;
    }

    [Fact]
    public void The_kind_the_permission_and_the_template_are_the_ones_the_screens_expect()
    {
        Assert.Equal(ImportKinds.Students, _handler.Kind);
        Assert.Equal(Permissions.ManageStaff, _handler.RequiredPermission);
        Assert.Equal(Header, _handler.Template[0]);
        Assert.Equal("student-template", _handler.TemplateName);
    }

    [Fact]
    public async Task A_sheet_with_only_a_header_is_empty()
    {
        var result = await _handler.CheckAsync(Context, SheetBuilder.Sheet(Header), CancellationToken.None);

        Assert.Equal("IMPORT_EMPTY", result.Error.Code);
    }

    [Fact]
    public async Task A_sheet_of_blank_rows_is_empty()
    {
        var result = await _handler.CheckAsync(Context, SheetBuilder.Sheet(Header, ["", "", "", "", ""]), CancellationToken.None);

        Assert.Equal("IMPORT_EMPTY", result.Error.Code);
    }

    [Fact]
    public async Task A_sheet_without_the_email_column_names_what_is_missing()
    {
        var result = await _handler.CheckAsync(
            Context,
            SheetBuilder.Sheet(["Name", "Phone"], ["Aarav Sharma", "9876543210"]),
            CancellationToken.None);

        Assert.Equal("IMPORT_COLUMNS_MISSING", result.Error.Code);
        Assert.Contains("Email", result.Error.Message);
    }

    [Fact]
    public async Task The_columns_may_be_in_any_order_and_under_the_names_people_use()
    {
        var result = await _handler.CheckAsync(
            Context,
            SheetBuilder.Sheet(["Gmail", "Student Name", "Mobile"], ["aarav@gmail.com", "Aarav Sharma", "98765 43210"]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.ValidRows);
    }

    [Fact]
    public async Task Good_rows_are_counted_as_valid()
    {
        var result = await _handler.CheckAsync(
            Context,
            SheetBuilder.Sheet(
                Header,
                ["Aarav Sharma", "aarav@gmail.com", "9876543210", "Kota", "JEE 2027 · Morning"],
                ["Diya Patel", "diya@gmail.com", "", "", ""]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.TotalRows);
        Assert.Equal(2, result.Value.ValidRows);
        Assert.Equal(0, result.Value.ErrorRows);
        Assert.Equal(0, result.Value.DuplicateRows);
        Assert.Empty(result.Value.Errors);
    }

    [Fact]
    public async Task The_batch_name_is_matched_without_regard_to_case_spaces_or_dots()
    {
        var result = await _handler.CheckAsync(
            Context,
            SheetBuilder.Sheet(Header, ["Aarav Sharma", "aarav@gmail.com", "", "", "jee 2027 morning"]),
            CancellationToken.None);

        Assert.Equal(1, result.Value.ValidRows);
    }

    [Fact]
    public async Task Each_bad_row_gets_a_message_on_the_column_and_the_row_it_came_from()
    {
        var result = await _handler.CheckAsync(
            Context,
            SheetBuilder.Sheet(
                Header,
                ["", "aarav@gmail.com", "", "", ""],
                ["Diya Patel", "not-an-email", "", "", ""],
                ["Meera Rao", "meera@gmail.com", "12345", "", ""],
                ["Kabir Khan", "kabir@gmail.com", "", "", "JEE 2026 Evening"],
                ["Ishaan Gupta", "ishaan@gmail.com", "9876543211", "Kota", ""]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(5, result.Value.TotalRows);
        Assert.Equal(4, result.Value.ErrorRows);
        Assert.Equal(1, result.Value.ValidRows);

        var errors = result.Value.Errors;
        Assert.Contains(errors, error => error.RowNumber == 2 && error.ColumnName == "Name");
        Assert.Contains(errors, error => error.RowNumber == 3 && error.ColumnName == "Email");
        Assert.Contains(errors, error => error.RowNumber == 4 && error.ColumnName == "Phone");
        var batchError = Assert.Single(errors, error => error.RowNumber == 5);
        Assert.Equal("Batch", batchError.ColumnName);
        Assert.Contains("was not found", batchError.Message);
    }

    [Fact]
    public async Task A_student_who_is_on_the_list_already_and_a_repeated_email_are_skipped_not_changed()
    {
        _subscriptions.FindStudentsByEmailAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<StudentLookup>>([new StudentLookup { Id = Guid.NewGuid(), EmailKey = KeyOf("aarav@gmail.com"), FullName = "Aarav Sharma" }]));

        var result = await _handler.CheckAsync(
            Context,
            SheetBuilder.Sheet(
                Header,
                ["Aarav Sharma", "aarav@gmail.com", "", "", ""],
                ["Diya Patel", "diya@gmail.com", "", "", ""],
                ["Diya P.", "Diya@Gmail.com", "", "", ""]),
            CancellationToken.None);

        Assert.Equal(3, result.Value.TotalRows);
        Assert.Equal(1, result.Value.ValidRows);
        Assert.Equal(2, result.Value.DuplicateRows);
        Assert.Equal(0, result.Value.ErrorRows);
    }

    [Fact]
    public async Task Students_beyond_the_seats_of_a_batch_are_reported_not_saved()
    {
        BatchesAre(new BatchRecord { Id = CrmTestData.BatchId, Name = "JEE 2027 · Morning", Seats = 2, SeatsFilled = 1 });

        var result = await _handler.CheckAsync(
            Context,
            SheetBuilder.Sheet(
                Header,
                ["Aarav Sharma", "aarav@gmail.com", "", "", "JEE 2027 · Morning"],
                ["Diya Patel", "diya@gmail.com", "", "", "JEE 2027 · Morning"]),
            CancellationToken.None);

        Assert.Equal(1, result.Value.ValidRows);
        Assert.Equal(1, result.Value.ErrorRows);
        var error = Assert.Single(result.Value.Errors);
        Assert.Equal(3, error.RowNumber);
        Assert.Equal("Batch", error.ColumnName);
        Assert.Contains("no seat left", error.Message);
    }

    [Fact]
    public async Task A_sheet_over_the_row_limit_is_refused()
    {
        var rows = new List<string[]> { Header };
        rows.AddRange(Enumerable.Range(0, ImportLimits.MaxRows + 1).Select(n => new[] { $"Student {n}", $"s{n}@gmail.com", "", "", "" }));

        var result = await _handler.CheckAsync(Context, SheetBuilder.Sheet(rows.ToArray()), CancellationToken.None);

        Assert.Equal("IMPORT_TOO_MANY_ROWS", result.Error.Code);
    }

    // ---- Saving ----

    [Fact]
    public async Task Saving_sends_only_the_good_rows_and_counts_the_rest_as_skipped()
    {
        IReadOnlyList<ImportStudentRow>? sent = null;
        var jobId = Guid.NewGuid();
        _imports.CommitStudentsAsync(TestData.TenantId, TestData.AdminId, jobId, Arg.Do<IReadOnlyList<ImportStudentRow>>(rows => sent = rows), Arg.Any<CancellationToken>())
            .Returns(1);

        var result = await _handler.CommitAsync(
            Context,
            jobId,
            SheetBuilder.Sheet(
                Header,
                ["Aarav Sharma", "aarav@gmail.com", "9876543210", "Kota", "JEE 2027 · Morning"],
                ["", "diya@gmail.com", "", "", ""]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.Imported);
        Assert.Equal(1, result.Value.Skipped);
        var row = Assert.Single(sent!);
        Assert.Equal("Aarav Sharma", row.Name);
        Assert.Equal("aarav@gmail.com", row.Email);
        Assert.Equal("9876543210", row.Phone);
        Assert.Equal("Kota", row.City);
        Assert.Equal(CrmTestData.BatchId, row.BatchId);
    }

    [Theory]
    [InlineData(-1, "BATCH_FULL")]
    [InlineData(-2, "IMPORT_EMAIL_TAKEN")]
    public async Task A_save_the_database_turns_down_says_why(int answer, string error)
    {
        _imports.CommitStudentsAsync(TestData.TenantId, TestData.AdminId, Arg.Any<Guid>(), Arg.Any<IReadOnlyList<ImportStudentRow>>(), Arg.Any<CancellationToken>())
            .Returns(answer);

        var result = await _handler.CommitAsync(
            Context,
            Guid.NewGuid(),
            SheetBuilder.Sheet(Header, ["Aarav Sharma", "aarav@gmail.com", "", "", ""]),
            CancellationToken.None);

        Assert.Equal(error, result.Error.Code);
    }
}

public sealed class LeadImportHandlerTests
{
    private static readonly string[] Header =
    [
        "Name", "Phone", "Email", "City", "Parent name", "Exam", "Target year", "Level", "Source", "Referred by", "Preferred batch",
        "Counsellor", "Course fee", "WhatsApp opt-in",
    ];

    private static readonly ImportContext Context = new(TestData.TenantId, TestData.AdminId);

    private readonly ILeadRepository _leads = Substitute.For<ILeadRepository>();
    private readonly IAccountRepository _accounts = CrmTestData.Accounts();
    private readonly IImportRepository _imports = Substitute.For<IImportRepository>();
    private readonly LeadImportHandler _handler;

    public LeadImportHandlerTests()
    {
        IReadOnlyList<CounsellorRecord> staff =
        [
            new CounsellorRecord { Id = CrmTestData.CounsellorId, FullName = "Neha Kapoor" },
            new CounsellorRecord { Id = TestData.AdminId, FullName = "Rajesh Kulkarni" },
        ];
        _leads.ListCounsellorsAsync(TestData.TenantId, Arg.Any<CancellationToken>()).Returns(staff);
        _leads.FindByPhonesAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<LeadPhoneRecord>>([]));
        _handler = new LeadImportHandler(_leads, _accounts, _imports);
    }

    private static string[] Lead(
        string name = "Rohan Mehta",
        string phone = "9876501234",
        string exam = "JEE Main",
        string year = "2027",
        string level = "class-12",
        string source = "instagram",
        string counsellor = "Neha Kapoor",
        string fee = "120000",
        string whatsapp = "yes") =>
        [name, phone, "rohan.mehta@gmail.com", "Kota", "Sunil Mehta", exam, year, level, source, string.Empty, "JEE 2027 · Morning", counsellor, fee, whatsapp];

    [Fact]
    public void The_kind_the_permission_and_the_template_are_the_ones_the_screens_expect()
    {
        Assert.Equal(ImportKinds.Leads, _handler.Kind);
        Assert.Equal(Permissions.EditLeads, _handler.RequiredPermission);
        Assert.Equal(Header, _handler.Template[0]);
        Assert.Equal("lead-template", _handler.TemplateName);
    }

    [Fact]
    public async Task A_sheet_without_a_required_column_names_the_ones_that_are_missing()
    {
        var result = await _handler.CheckAsync(
            Context,
            SheetBuilder.Sheet(["Name", "Phone"], ["Rohan Mehta", "9876501234"]),
            CancellationToken.None);

        Assert.Equal("IMPORT_COLUMNS_MISSING", result.Error.Code);
        Assert.Contains("Exam", result.Error.Message);
        Assert.Contains("Course fee", result.Error.Message);
    }

    [Fact]
    public async Task A_complete_row_is_valid()
    {
        var result = await _handler.CheckAsync(Context, SheetBuilder.Sheet(Header, Lead()), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.TotalRows);
        Assert.Equal(1, result.Value.ValidRows);
        Assert.Empty(result.Value.Errors);
    }

    [Fact]
    public async Task Each_bad_value_gets_a_message_on_its_column()
    {
        var result = await _handler.CheckAsync(
            Context,
            SheetBuilder.Sheet(
                Header,
                Lead(phone: "12345"),
                Lead(phone: "9876501235", exam: "CLAT"),
                Lead(phone: "9876501236", level: "grade 5"),
                Lead(phone: "9876501237", source: "newspaper"),
                Lead(phone: "9876501238", fee: "500"),
                Lead(phone: "9876501239", fee: "lots"),
                Lead(phone: "9876501240", whatsapp: "maybe"),
                Lead(phone: "9876501241", year: "next year"),
                Lead(phone: "9876501242", counsellor: "Nobody Here")),
            CancellationToken.None);

        Assert.Equal(9, result.Value.ErrorRows);
        Assert.Equal(0, result.Value.ValidRows);
        var columns = result.Value.Errors.Select(error => (error.RowNumber, error.ColumnName)).ToList();
        Assert.Contains((2, "Phone"), columns);
        Assert.Contains((3, "Exam"), columns);
        Assert.Contains((4, "Level"), columns);
        Assert.Contains((5, "Source"), columns);
        Assert.Contains((6, "Course fee"), columns);
        Assert.Contains((7, "Course fee"), columns);
        Assert.Contains((8, "WhatsApp opt-in"), columns);
        Assert.Contains((9, "Target year"), columns);
        Assert.Contains((10, "Counsellor"), columns);
    }

    [Fact]
    public async Task A_target_year_is_ignored_for_exams_that_run_once()
    {
        var result = await _handler.CheckAsync(Context, SheetBuilder.Sheet(Header, Lead(exam: "SSC CGL", year: "whenever")), CancellationToken.None);

        Assert.Equal(1, result.Value.ValidRows);
        Assert.Empty(result.Value.Errors);
    }

    [Fact]
    public async Task A_blank_counsellor_means_the_person_who_uploaded_the_sheet()
    {
        var result = await _handler.CheckAsync(Context, SheetBuilder.Sheet(Header, Lead(counsellor: string.Empty)), CancellationToken.None);

        Assert.Equal(1, result.Value.ValidRows);
    }

    [Fact]
    public async Task A_blank_counsellor_is_an_error_when_the_uploader_is_not_a_counsellor_or_admin()
    {
        var stranger = new ImportContext(TestData.TenantId, Guid.NewGuid());

        var result = await _handler.CheckAsync(stranger, SheetBuilder.Sheet(Header, Lead(counsellor: string.Empty)), CancellationToken.None);

        Assert.Equal(0, result.Value.ValidRows);
        Assert.Contains(result.Value.Errors, error => error.ColumnName == "Counsellor");
    }

    [Fact]
    public async Task A_phone_that_is_a_lead_already_and_a_repeated_phone_are_skipped()
    {
        _leads.FindByPhonesAsync(TestData.TenantId, Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<LeadPhoneRecord>>([new LeadPhoneRecord { Phone = "9876501234", Name = "Sunita Verma" }]));

        var result = await _handler.CheckAsync(
            Context,
            SheetBuilder.Sheet(
                Header,
                Lead(phone: "9876501234"),
                Lead(phone: "9876501299"),
                Lead(phone: "+91 98765 01299")),
            CancellationToken.None);

        Assert.Equal(3, result.Value.TotalRows);
        Assert.Equal(1, result.Value.ValidRows);
        Assert.Equal(2, result.Value.DuplicateRows);
        Assert.Equal(0, result.Value.ErrorRows);
    }

    // ---- Saving ----

    [Fact]
    public async Task Saving_sends_each_lead_with_the_standard_quote_and_who_uploaded_it()
    {
        IReadOnlyList<ImportLeadRow>? sent = null;
        var jobId = Guid.NewGuid();
        _imports.CommitLeadsAsync(TestData.TenantId, TestData.AdminId, "Rajesh Kulkarni", jobId, Arg.Do<IReadOnlyList<ImportLeadRow>>(rows => sent = rows), Arg.Any<CancellationToken>())
            .Returns(1);

        var result = await _handler.CommitAsync(
            Context,
            jobId,
            SheetBuilder.Sheet(Header, Lead(), Lead(phone: "12345")),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.Imported);
        Assert.Equal(1, result.Value.Skipped);

        var row = Assert.Single(sent!);
        Assert.Equal("Rohan Mehta", row.Name);
        Assert.Equal("9876501234", row.Phone);
        Assert.Equal("jee-main", row.ExamCode);
        Assert.Equal(2027, row.TargetYear);
        Assert.Equal("class-12", row.Level);
        Assert.Equal("instagram", row.Source);
        Assert.Equal(CrmTestData.CounsellorId, row.CounsellorId);
        Assert.Equal(120000m, row.CourseFee);
        Assert.Equal(48000m, row.AdmissionPayment);
        Assert.Equal(3, row.InstalmentCount);
        Assert.True(row.WhatsappOptIn);
    }

    [Fact]
    public async Task A_phone_that_became_a_lead_after_the_check_asks_for_the_sheet_again()
    {
        _imports.CommitLeadsAsync(TestData.TenantId, TestData.AdminId, Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyList<ImportLeadRow>>(), Arg.Any<CancellationToken>())
            .Returns(-2);

        var result = await _handler.CommitAsync(Context, Guid.NewGuid(), SheetBuilder.Sheet(Header, Lead()), CancellationToken.None);

        Assert.Equal("IMPORT_PHONE_TAKEN", result.Error.Code);
    }
}
