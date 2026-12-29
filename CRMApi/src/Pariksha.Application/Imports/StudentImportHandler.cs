using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Content;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Imports;

/// <summary>
/// Imports students from a sheet: name, Gmail, phone, city and batch. A student who is on the list already is skipped, not changed.
/// The student gets an account that is ready for their first Google sign-in, and the series of their batch.
/// </summary>
public sealed class StudentImportHandler : IImportHandler
{
    private static readonly SheetColumn[] Columns =
    [
        new("name", "Name", ["name", "studentname", "fullname"], true),
        new("email", "Email", ["email", "gmail", "emailaddress", "gmailaddress"], true),
        new("phone", "Phone", ["phone", "mobile", "phonenumber", "mobilenumber"], false),
        new("city", "City", ["city", "town"], false),
        new("batch", "Batch", ["batch", "batchname"], false),
    ];

    private readonly IBatchRepository _batches;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly IImportRepository _imports;

    public StudentImportHandler(IBatchRepository batches, ISubscriptionRepository subscriptions, IImportRepository imports)
    {
        _batches = batches;
        _subscriptions = subscriptions;
        _imports = imports;
    }

    public string Kind => ImportKinds.Students;

    public string RequiredPermission => Permissions.ManageStaff;

    public IReadOnlyList<IReadOnlyList<string>> Template { get; } =
    [
        ["Name", "Email", "Phone", "City", "Batch"],
        ["Aarav Sharma", "aarav.sharma@gmail.com", "9876543210", "Kota", "JEE 2027 · Morning"],
        ["Diya Patel", "diya.patel@gmail.com", "9812345678", "Pune", "NEET 2027 · Evening"],
    ];

    public string TemplateName => "student-template";

    public async Task<Result<ImportCheck>> CheckAsync(ImportContext context, SheetData sheet, CancellationToken cancellationToken)
    {
        var run = await RunAsync(context, sheet, cancellationToken);
        if (run.IsFailure)
        {
            return run.Error;
        }

        var value = run.Value;
        return new ImportCheck(value.TotalRows, value.Valid.Count, value.ErrorRows, value.DuplicateRows, value.Errors);
    }

    public async Task<Result<ImportSaved>> CommitAsync(ImportContext context, Guid jobId, SheetData sheet, CancellationToken cancellationToken)
    {
        var run = await RunAsync(context, sheet, cancellationToken);
        if (run.IsFailure)
        {
            return run.Error;
        }

        var value = run.Value;
        var saved = await _imports.CommitStudentsAsync(context.TenantId, context.UserId, jobId, value.Valid, cancellationToken);
        return saved switch
        {
            -1 => Errors.BatchFull,
            -2 => Errors.ImportEmailTaken,
            _ => new ImportSaved(saved, value.ErrorRows + value.DuplicateRows),
        };
    }

    // ------------------------------------------------------------------ Checking

    private sealed record Checked(
        int TotalRows,
        int ErrorRows,
        int DuplicateRows,
        IReadOnlyList<ImportErrorRecord> Errors,
        IReadOnlyList<ImportStudentRow> Valid);

    private async Task<Result<Checked>> RunAsync(ImportContext context, SheetData sheet, CancellationToken cancellationToken)
    {
        var rows = sheet.Rows;
        if (rows.Count < 2)
        {
            return Errors.ImportEmpty;
        }

        var (index, missing) = SheetColumns.Find(rows[0], Columns);
        if (missing.Count > 0)
        {
            return Errors.ImportColumnsMissing(missing);
        }

        var filled = rows.Skip(1).Count(row => !SheetColumns.IsBlank(row));
        if (filled == 0)
        {
            return Errors.ImportEmpty;
        }

        if (filled > ImportLimits.MaxRows)
        {
            return Errors.ImportTooManyRows(ImportLimits.MaxRows);
        }

        var batches = await _batches.ListAsync(context.TenantId, cancellationToken);
        var batchByName = new Dictionary<string, BatchRecord>(StringComparer.Ordinal);
        foreach (var batch in batches)
        {
            batchByName.TryAdd(SheetVocabulary.Normal(batch.Name), batch);
        }

        var errors = new List<ImportErrorRecord>();
        var failedRows = new HashSet<int>();
        var candidates = new List<(int RowNumber, ImportStudentRow Row)>();

        for (var i = 1; i < rows.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (SheetColumns.IsBlank(rows[i]))
            {
                continue;
            }

            var rowNumber = i + 1;
            var before = errors.Count;
            var row = CheckRow(rows[i], index, rowNumber, batches, batchByName, errors);
            if (errors.Count > before || row is null)
            {
                failedRows.Add(rowNumber);
                continue;
            }

            candidates.Add((rowNumber, row));
        }

        // Students who are on the list already, and a Gmail that appears twice in the sheet, are skipped.
        var keys = candidates.Select(candidate => candidate.Row.EmailKey).Distinct().ToList();
        var known = keys.Count == 0
            ? new HashSet<string>(StringComparer.Ordinal)
            : (await _subscriptions.FindStudentsByEmailAsync(context.TenantId, keys, cancellationToken)).Select(student => student.EmailKey).ToHashSet(StringComparer.Ordinal);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var valid = new List<(int RowNumber, ImportStudentRow Row)>();
        var duplicates = 0;
        foreach (var candidate in candidates)
        {
            if (known.Contains(candidate.Row.EmailKey) || !seen.Add(candidate.Row.EmailKey))
            {
                duplicates++;
                continue;
            }

            valid.Add(candidate);
        }

        // A batch cannot take more students than it has seats. The rows that do not fit are reported, not saved.
        var accepted = new List<ImportStudentRow>();
        var used = new Dictionary<Guid, int>();
        foreach (var (rowNumber, row) in valid)
        {
            if (row.BatchId is { } batchId)
            {
                var batch = batches.First(item => item.Id == batchId);
                used.TryGetValue(batchId, out var already);
                if (batch.SeatsFilled + already >= batch.Seats)
                {
                    errors.Add(new ImportErrorRecord
                    {
                        RowNumber = rowNumber,
                        ColumnName = "Batch",
                        Message = $"\"{batch.Name}\" has no seat left.",
                        Fix = "Choose another batch, or ask the admin to add seats.",
                    });
                    failedRows.Add(rowNumber);
                    continue;
                }

                used[batchId] = already + 1;
            }

            accepted.Add(row);
        }

        return new Checked(filled, failedRows.Count, duplicates, errors.OrderBy(error => error.RowNumber).ToList(), accepted);
    }

    private static ImportStudentRow? CheckRow(
        IReadOnlyList<string> cells,
        Dictionary<string, int> index,
        int rowNumber,
        IReadOnlyList<BatchRecord> batches,
        Dictionary<string, BatchRecord> batchByName,
        List<ImportErrorRecord> errors)
    {
        var problems = 0;

        void Fail(string column, string message, string fix)
        {
            problems++;
            errors.Add(new ImportErrorRecord { RowNumber = rowNumber, ColumnName = column, Message = message, Fix = fix });
        }

        var name = SheetColumns.Cell(cells, index, "name");
        if (name.Length < 2)
        {
            Fail("Name", "The name is empty.", "Write the student's full name.");
        }
        else if (name.Length > 120)
        {
            Fail("Name", "The name is too long.", "Use at most 120 characters.");
        }

        var emailText = SheetColumns.Cell(cells, index, "email");
        string email = string.Empty;
        string emailKey = string.Empty;
        if (emailText.Length == 0)
        {
            Fail("Email", "The email is empty.", "Write the Gmail address the student signs in with.");
        }
        else if (!EmailNormalizer.TryNormalize(emailText, out email, out emailKey))
        {
            Fail("Email", $"\"{emailText}\" is not an email address.", "Write the Gmail address the student signs in with.");
        }

        var phone = string.Empty;
        var phoneText = SheetColumns.Cell(cells, index, "phone");
        if (phoneText.Length > 0 && !PhoneNumbers.TryNormalize(phoneText, out phone))
        {
            Fail("Phone", $"\"{phoneText}\" is not a mobile number.", "Use 10 digits that start with 6, 7, 8 or 9, or leave it empty.");
        }

        var city = SheetColumns.Cell(cells, index, "city");
        if (city.Length > 80)
        {
            Fail("City", "The city is too long.", "Use at most 80 characters.");
        }

        Guid? batchId = null;
        var batchText = SheetColumns.Cell(cells, index, "batch");
        if (batchText.Length > 0)
        {
            if (batchByName.TryGetValue(SheetVocabulary.Normal(batchText), out var batch))
            {
                batchId = batch.Id;
            }
            else
            {
                var guess = DidYouMean.Find(batchText, batches.Select(item => item.Name));
                Fail(
                    "Batch",
                    $"Batch \"{batchText}\" was not found.",
                    guess is not null ? $"Did you mean \"{guess}\"?" : "Use the name of a batch as it is on the Batches screen, or leave it empty.");
            }
        }

        return problems > 0 ? null : new ImportStudentRow(Guid.CreateVersion7(), email, emailKey, name, phone, city, batchId);
    }
}
