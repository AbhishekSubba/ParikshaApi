using System.Text;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Imports;
using Pariksha.Application.Services;
using Pariksha.Domain.Content;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Tests;

public sealed class ImportServiceTests
{
    private static readonly byte[] SomeFile = [1, 2, 3, 4];

    private readonly IImportHandler _handler = Substitute.For<IImportHandler>();
    private readonly IImportRepository _imports = Substitute.For<IImportRepository>();
    private readonly ISheetReader _reader = Substitute.For<ISheetReader>();
    private readonly IWorkbookWriter _writer = Substitute.For<IWorkbookWriter>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ImportService _service;
    private NewImportJob? _stored;

    public ImportServiceTests()
    {
        SignedInAs(TestData.AdminId, TestData.TenantId, Roles.InstituteAdmin);

        _handler.Kind.Returns(ImportKinds.Questions);
        _handler.RequiredPermission.Returns(Permissions.EditQuestions);
        _handler.TemplateName.Returns("question-template");
        _handler.Template.Returns(new IReadOnlyList<string>[] { new[] { "Exam", "Subject" }, new[] { "jee", "Physics" } });

        _reader.ReadAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<SheetData>>(new SheetData("Sheet1", new IReadOnlyList<string>[] { new[] { "Exam" } })));

        _handler.CheckAsync(Arg.Any<ImportContext>(), Arg.Any<SheetData>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<ImportCheck>>(new ImportCheck(3, 2, 1, 0, [Problem(2, "Exam")])));

        _imports.CreateAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<NewImportJob>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _stored = call.ArgAt<NewImportJob>(2);
                return Task.CompletedTask;
            });

        _service = new ImportService(new[] { _handler }, _imports, _reader, _writer, _currentUser);
    }

    private void SignedInAs(Guid userId, Guid? tenantId, string role)
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.UserId.Returns(userId);
        _currentUser.TenantId.Returns(tenantId);
        _currentUser.Role.Returns(role);
    }

    private static ImportErrorRecord Problem(int row, string column, string message = "\"CAT\" is not an exam we teach.", string fix = "Use JEE, NEET, UPSC, SSC or Banking.") =>
        new() { RowNumber = row, ColumnName = column, Message = message, Fix = fix };

    private static ImportJobRecord Job(string status = ImportStatuses.Previewed, bool truncated = false, string fileName = "questions.xlsx") => new()
    {
        Id = Guid.CreateVersion7(),
        Kind = ImportKinds.Questions,
        FileName = fileName,
        SheetName = "Sheet1",
        SizeBytes = 4,
        Status = status,
        TotalRows = 3,
        ValidRows = 2,
        ErrorRows = 1,
        ErrorsTruncated = truncated,
        CreatedAt = new DateTimeOffset(2026, 12, 5, 9, 0, 0, TimeSpan.Zero),
    };

    private void JobExists(Guid id, ImportJobRecord job) =>
        _imports.GetAsync(TestData.TenantId, TestData.AdminId, id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ImportJobRecord?>(job));

    private void JobCanBeClaimed(Guid id) =>
        _imports.ClaimAsync(TestData.TenantId, TestData.AdminId, id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ClaimedImport?>(new ClaimedImport { Kind = ImportKinds.Questions, FileName = "questions.xlsx", FileContent = SomeFile }));

    private static string CsvText(DownloadFile file)
    {
        // The first three bytes are the byte order mark that makes Excel read the file as UTF-8.
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, file.Content.Take(3).ToArray());
        return Encoding.UTF8.GetString(file.Content, 3, file.Content.Length - 3);
    }

    // ---- Upload ----

    [Fact]
    public async Task Uploading_without_an_institute_is_refused()
    {
        SignedInAs(TestData.AdminId, null, Roles.InstituteAdmin);

        var result = await _service.UploadAsync("questions", "q.xlsx", SomeFile, CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task A_kind_that_is_not_students_leads_or_questions_is_refused()
    {
        var result = await _service.UploadAsync("invoices", "q.xlsx", SomeFile, CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.True(result.Error.Details!.ContainsKey("kind"));
    }

    [Fact]
    public async Task A_kind_that_is_not_built_yet_says_so()
    {
        var result = await _service.UploadAsync("students", "q.xlsx", SomeFile, CancellationToken.None);

        Assert.Equal("IMPORT_KIND_NOT_SUPPORTED", result.Error.Code);
    }

    [Fact]
    public async Task A_person_who_cannot_edit_questions_cannot_upload_a_question_sheet()
    {
        SignedInAs(TestData.AdminId, TestData.TenantId, Roles.Counsellor);

        var result = await _service.UploadAsync("questions", "q.xlsx", SomeFile, CancellationToken.None);

        Assert.Equal("FORBIDDEN", result.Error.Code);
        await _reader.DidNotReceiveWithAnyArgs().ReadAsync(default!, default!, default);
    }

    [Fact]
    public async Task A_teacher_may_upload_a_question_sheet()
    {
        SignedInAs(TestData.TeacherId, TestData.TenantId, Roles.Teacher);

        var result = await _service.UploadAsync("questions", "q.xlsx", SomeFile, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
    }

    [Fact]
    public async Task A_file_over_ten_megabytes_is_refused_before_it_is_read()
    {
        var tooBig = new byte[ImportLimits.MaxFileBytes + 1];

        var result = await _service.UploadAsync("questions", "q.xlsx", tooBig, CancellationToken.None);

        Assert.Equal("FILE_TOO_LARGE", result.Error.Code);
        Assert.Contains("10 MB", result.Error.Message);
        await _reader.DidNotReceiveWithAnyArgs().ReadAsync(default!, default!, default);
    }

    [Fact]
    public async Task A_file_that_cannot_be_read_is_reported_and_nothing_is_stored()
    {
        _reader.ReadAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<SheetData>>(Errors.ImportFileUnreadable));

        var result = await _service.UploadAsync("questions", "q.xlsx", SomeFile, CancellationToken.None);

        Assert.Equal("IMPORT_FILE_UNREADABLE", result.Error.Code);
        await _handler.DidNotReceiveWithAnyArgs().CheckAsync(default!, default!, default);
        await _imports.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default);
    }

    [Fact]
    public async Task A_sheet_the_handler_refuses_is_reported_and_nothing_is_stored()
    {
        _handler.CheckAsync(Arg.Any<ImportContext>(), Arg.Any<SheetData>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<ImportCheck>>(Errors.ImportEmpty));

        var result = await _service.UploadAsync("questions", "q.xlsx", SomeFile, CancellationToken.None);

        Assert.Equal("IMPORT_EMPTY", result.Error.Code);
        await _imports.DidNotReceiveWithAnyArgs().CreateAsync(default, default, default!, default);
    }

    [Fact]
    public async Task A_checked_sheet_is_stored_and_the_preview_shows_what_was_found()
    {
        var result = await _service.UploadAsync("questions", "../../etc/questions.xlsx", SomeFile, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        var preview = result.Value;
        Assert.Equal("questions", preview.Kind);
        Assert.Equal("questions.xlsx", preview.FileName); // Only the file name is kept, never a path.
        Assert.Equal("Sheet1", preview.SheetName);
        Assert.Equal(4, preview.SizeBytes);
        Assert.Equal(3, preview.TotalRows);
        Assert.Equal(2, preview.ValidRows);
        Assert.Equal(1, preview.ErrorRows);
        Assert.Equal(0, preview.DuplicateRows);
        Assert.False(preview.ErrorsTruncated);

        var error = Assert.Single(preview.Errors);
        Assert.Equal(2, error.Row);
        Assert.Equal("Exam", error.Column);
        Assert.Equal("Use JEE, NEET, UPSC, SSC or Banking.", error.Fix);

        Assert.NotNull(_stored);
        Assert.Equal(preview.ImportId, _stored.Id);
        Assert.Equal("questions.xlsx", _stored.FileName);
        Assert.Equal(SomeFile, _stored.Content);
        Assert.Equal(2, _stored.ValidRows);
        Assert.Single(_stored.Errors);
        Assert.False(_stored.ErrorsTruncated);
    }

    [Fact]
    public async Task A_file_with_no_name_is_stored_as_sheet()
    {
        var result = await _service.UploadAsync("questions", "  ", SomeFile, CancellationToken.None);

        Assert.Equal("sheet", result.Value.FileName);
    }

    [Fact]
    public async Task Only_the_first_two_thousand_problems_are_stored_and_the_counts_stay_exact()
    {
        var many = Enumerable.Range(2, 2500).Select(row => Problem(row, "Exam")).ToList();
        _handler.CheckAsync(Arg.Any<ImportContext>(), Arg.Any<SheetData>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<ImportCheck>>(new ImportCheck(2500, 0, 2500, 0, many)));

        var result = await _service.UploadAsync("questions", "q.xlsx", SomeFile, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.ErrorsTruncated);
        Assert.Equal(ImportLimits.MaxStoredErrors, result.Value.Errors.Count);
        Assert.Equal(2500, result.Value.ErrorRows);
        Assert.Equal(ImportLimits.MaxStoredErrors, _stored!.Errors.Count);
        Assert.True(_stored.ErrorsTruncated);
    }

    // ---- Confirm ----

    [Fact]
    public async Task Confirming_without_an_institute_is_refused()
    {
        SignedInAs(TestData.AdminId, null, Roles.InstituteAdmin);

        var result = await _service.ConfirmAsync(Guid.CreateVersion7(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Fact]
    public async Task An_upload_that_is_unknown_or_someone_elses_has_expired()
    {
        var id = Guid.CreateVersion7();
        _imports.GetAsync(TestData.TenantId, TestData.AdminId, id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<ImportJobRecord?>(null));

        var result = await _service.ConfirmAsync(id, CancellationToken.None);

        Assert.Equal("IMPORT_EXPIRED", result.Error.Code);
        await _imports.DidNotReceiveWithAnyArgs().ClaimAsync(default, default, default, default);
    }

    [Theory]
    [InlineData(ImportStatuses.Processing)]
    [InlineData(ImportStatuses.Completed)]
    [InlineData(ImportStatuses.Cancelled)]
    [InlineData(ImportStatuses.Failed)]
    public async Task An_upload_that_was_already_used_has_expired(string status)
    {
        var id = Guid.CreateVersion7();
        JobExists(id, Job(status));

        var result = await _service.ConfirmAsync(id, CancellationToken.None);

        Assert.Equal("IMPORT_EXPIRED", result.Error.Code);
        await _imports.DidNotReceiveWithAnyArgs().ClaimAsync(default, default, default, default);
    }

    [Fact]
    public async Task A_person_whose_role_no_longer_allows_it_cannot_confirm()
    {
        var id = Guid.CreateVersion7();
        JobExists(id, Job());
        SignedInAs(TestData.AdminId, TestData.TenantId, Roles.Accounts);

        var result = await _service.ConfirmAsync(id, CancellationToken.None);

        Assert.Equal("FORBIDDEN", result.Error.Code);
        await _imports.DidNotReceiveWithAnyArgs().ClaimAsync(default, default, default, default);
    }

    [Fact]
    public async Task A_second_click_finds_nothing_to_take()
    {
        var id = Guid.CreateVersion7();
        JobExists(id, Job());
        _imports.ClaimAsync(TestData.TenantId, TestData.AdminId, id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<ClaimedImport?>(null));

        var result = await _service.ConfirmAsync(id, CancellationToken.None);

        Assert.Equal("IMPORT_EXPIRED", result.Error.Code);
        await _handler.DidNotReceiveWithAnyArgs().CommitAsync(default!, default, default!, default);
    }

    [Fact]
    public async Task Confirming_saves_the_valid_rows_and_reports_how_many_were_skipped()
    {
        var id = Guid.CreateVersion7();
        JobExists(id, Job());
        JobCanBeClaimed(id);
        _handler.CommitAsync(Arg.Any<ImportContext>(), id, Arg.Any<SheetData>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<ImportSaved>>(new ImportSaved(2, 1)));

        var result = await _service.ConfirmAsync(id, CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Equal(2, result.Value.Imported);
        Assert.Equal(1, result.Value.Skipped);
        await _imports.DidNotReceiveWithAnyArgs().FailAsync(default, default, default);
        await _handler.Received(1).CommitAsync(
            Arg.Is<ImportContext>(context => context.TenantId == TestData.TenantId && context.UserId == TestData.AdminId),
            id,
            Arg.Any<SheetData>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_stored_file_that_can_no_longer_be_read_closes_the_job()
    {
        var id = Guid.CreateVersion7();
        JobExists(id, Job());
        JobCanBeClaimed(id);
        _reader.ReadAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<SheetData>>(Errors.ImportFileUnreadable));

        var result = await _service.ConfirmAsync(id, CancellationToken.None);

        Assert.Equal("IMPORT_FILE_UNREADABLE", result.Error.Code);
        await _imports.Received(1).FailAsync(TestData.TenantId, id, CancellationToken.None);
    }

    [Fact]
    public async Task A_handler_that_refuses_the_rows_closes_the_job_and_passes_the_error_on()
    {
        var id = Guid.CreateVersion7();
        JobExists(id, Job());
        JobCanBeClaimed(id);
        _handler.CommitAsync(Arg.Any<ImportContext>(), id, Arg.Any<SheetData>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Result<ImportSaved>>(Errors.ImportEmpty));

        var result = await _service.ConfirmAsync(id, CancellationToken.None);

        Assert.Equal("IMPORT_EMPTY", result.Error.Code);
        await _imports.Received(1).FailAsync(TestData.TenantId, id, CancellationToken.None);
    }

    [Fact]
    public async Task A_crash_while_saving_closes_the_job_and_is_not_hidden()
    {
        var id = Guid.CreateVersion7();
        JobExists(id, Job());
        JobCanBeClaimed(id);
        _handler.CommitAsync(Arg.Any<ImportContext>(), id, Arg.Any<SheetData>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("database is down"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ConfirmAsync(id, CancellationToken.None));

        await _imports.Received(1).FailAsync(TestData.TenantId, id, CancellationToken.None);
    }

    // ---- Cancel ----

    [Fact]
    public async Task Cancelling_throws_the_upload_away()
    {
        var id = Guid.CreateVersion7();

        var result = await _service.CancelAsync(id, CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _imports.Received(1).CancelAsync(TestData.TenantId, TestData.AdminId, id, CancellationToken.None);
    }

    [Fact]
    public async Task Cancelling_without_an_institute_is_refused()
    {
        SignedInAs(TestData.AdminId, null, Roles.InstituteAdmin);

        var result = await _service.CancelAsync(Guid.CreateVersion7(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    // ---- Error report ----

    [Fact]
    public async Task The_error_report_is_a_csv_that_excel_reads_as_utf8()
    {
        var id = Guid.CreateVersion7();
        JobExists(id, Job());
        _imports.GetErrorsAsync(TestData.TenantId, TestData.AdminId, id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ImportErrorRecord>>([Problem(2, "Exam"), Problem(5, "Topic", "Topic \"Gravity\", is wrong", "Did you mean \"Gravitation\"?")]));

        var result = await _service.GetErrorReportAsync(id, "csv", CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Equal("questions-problems.csv", result.Value.FileName);
        Assert.Equal(ImportService.CsvType, result.Value.ContentType);

        var lines = CsvText(result.Value).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Row,Column,Problem,How to fix", lines[0]);
        Assert.Equal("2,Exam,\"\"\"CAT\"\" is not an exam we teach.\",\"Use JEE, NEET, UPSC, SSC or Banking.\"", lines[1]);
        Assert.Equal("5,Topic,\"Topic \"\"Gravity\"\", is wrong\",\"Did you mean \"\"Gravitation\"\"?\"", lines[2]);
        Assert.Equal(3, lines.Length);
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://evil\")")]
    [InlineData("+1+1")]
    [InlineData("-2+3")]
    [InlineData("@SUM(A1)")]
    public async Task Text_that_excel_would_run_as_a_formula_gets_an_apostrophe(string dangerous)
    {
        var id = Guid.CreateVersion7();
        JobExists(id, Job());
        _imports.GetErrorsAsync(TestData.TenantId, TestData.AdminId, id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ImportErrorRecord>>([Problem(2, "Question text", dangerous, "Fix it")]));

        var result = await _service.GetErrorReportAsync(id, "csv", CancellationToken.None);

        var text = CsvText(result.Value);
        Assert.Contains("'" + dangerous.Replace("\"", "\"\""), text);
    }

    [Fact]
    public async Task A_report_for_a_long_list_says_it_is_cut_short()
    {
        var id = Guid.CreateVersion7();
        JobExists(id, Job(truncated: true));
        _imports.GetErrorsAsync(TestData.TenantId, TestData.AdminId, id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ImportErrorRecord>>([Problem(2, "Exam")]));

        var result = await _service.GetErrorReportAsync(id, "csv", CancellationToken.None);

        var lines = CsvText(result.Value).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);
        Assert.Contains($"Only the first {ImportLimits.MaxStoredErrors:N0} problems are listed.", lines[2]);
    }

    [Fact]
    public async Task The_error_report_can_be_an_excel_file()
    {
        var id = Guid.CreateVersion7();
        JobExists(id, Job(fileName: "term-1.xlsx"));
        _imports.GetErrorsAsync(TestData.TenantId, TestData.AdminId, id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ImportErrorRecord>>([Problem(2, "Exam")]));
        IReadOnlyList<IReadOnlyList<string>>? written = null;
        _writer.WriteTable("Problems", Arg.Any<IReadOnlyList<IReadOnlyList<string>>>())
            .Returns(call =>
            {
                written = call.ArgAt<IReadOnlyList<IReadOnlyList<string>>>(1);
                return new byte[] { 9, 9, 9 };
            });

        var result = await _service.GetErrorReportAsync(id, "xlsx", CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Equal(new byte[] { 9, 9, 9 }, result.Value.Content);
        Assert.Equal(ImportService.XlsxType, result.Value.ContentType);
        Assert.Equal("term-1-problems.xlsx", result.Value.FileName);
        Assert.Equal(new[] { "Row", "Column", "Problem", "How to fix" }, written![0].ToArray());
        Assert.Equal("2", written[1][0]);
    }

    [Fact]
    public async Task An_error_report_in_another_format_is_refused()
    {
        var result = await _service.GetErrorReportAsync(Guid.CreateVersion7(), "pdf", CancellationToken.None);

        Assert.Equal("VALIDATION_FAILED", result.Error.Code);
        Assert.True(result.Error.Details!.ContainsKey("format"));
    }

    [Fact]
    public async Task An_error_report_for_an_upload_that_is_gone_says_so()
    {
        var id = Guid.CreateVersion7();
        _imports.GetAsync(TestData.TenantId, TestData.AdminId, id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<ImportJobRecord?>(null));

        var result = await _service.GetErrorReportAsync(id, "csv", CancellationToken.None);

        Assert.Equal("IMPORT_EXPIRED", result.Error.Code);
    }

    // ---- Template ----

    [Fact]
    public async Task The_template_is_a_csv_with_the_column_names_and_sample_rows()
    {
        var result = await _service.GetTemplateAsync("questions", "csv", CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Code : string.Empty);
        Assert.Equal("question-template.csv", result.Value.FileName);
        var lines = CsvText(result.Value).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(new[] { "Exam,Subject", "jee,Physics" }, lines);
    }

    [Fact]
    public async Task The_template_can_be_an_excel_file()
    {
        _writer.WriteTable("Template", Arg.Any<IReadOnlyList<IReadOnlyList<string>>>()).Returns(new byte[] { 7 });

        var result = await _service.GetTemplateAsync("questions", "xlsx", CancellationToken.None);

        Assert.Equal(new byte[] { 7 }, result.Value.Content);
        Assert.Equal("question-template.xlsx", result.Value.FileName);
        Assert.Equal(ImportService.XlsxType, result.Value.ContentType);
    }

    [Fact]
    public async Task The_template_is_for_people_who_can_import()
    {
        SignedInAs(TestData.AdminId, TestData.TenantId, Roles.Student);

        var result = await _service.GetTemplateAsync("questions", "csv", CancellationToken.None);

        Assert.Equal("FORBIDDEN", result.Error.Code);
    }

    [Fact]
    public async Task The_template_needs_an_institute()
    {
        SignedInAs(TestData.AdminId, null, Roles.InstituteAdmin);

        var result = await _service.GetTemplateAsync("questions", "csv", CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
    }

    [Theory]
    [InlineData("questions", "pdf", "VALIDATION_FAILED")]
    [InlineData("invoices", "csv", "VALIDATION_FAILED")]
    [InlineData("students", "csv", "IMPORT_KIND_NOT_SUPPORTED")]
    public async Task A_template_that_does_not_exist_is_refused(string kind, string format, string code)
    {
        var result = await _service.GetTemplateAsync(kind, format, CancellationToken.None);

        Assert.Equal(code, result.Error.Code);
    }
}
