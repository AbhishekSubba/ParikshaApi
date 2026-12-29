using System.Globalization;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Content;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Imports;

/// <summary>
/// Imports leads from a sheet, for example the list a walk-in desk or an Instagram campaign collected. A phone number that is
/// already a lead is skipped, not changed. Every lead starts as new, with the standard payment plan for its fee.
/// </summary>
public sealed class LeadImportHandler : IImportHandler
{
    private static readonly SheetColumn[] Columns =
    [
        new("name", "Name", ["name", "leadname", "studentname", "fullname"], true),
        new("phone", "Phone", ["phone", "mobile", "phonenumber", "mobilenumber"], true),
        new("email", "Email", ["email", "gmail", "emailaddress"], false),
        new("city", "City", ["city", "town"], false),
        new("parent", "Parent name", ["parentname", "parent", "guardian", "guardianname"], false),
        new("exam", "Exam", ["exam", "course", "program"], true),
        new("year", "Target year", ["targetyear", "year"], false),
        new("level", "Level", ["level", "class", "studying"], true),
        new("source", "Source", ["source", "leadsource"], true),
        new("referredBy", "Referred by", ["referredby", "referrer"], false),
        new("batch", "Preferred batch", ["preferredbatch", "batch"], false),
        new("counsellor", "Counsellor", ["counsellor", "counselor", "owner", "assignedto"], false),
        new("fee", "Course fee", ["coursefee", "fee", "fees"], true),
        new("whatsapp", "WhatsApp opt-in", ["whatsappoptin", "whatsapp", "optin"], false),
    ];

    private static readonly Dictionary<string, string> LevelNames = LeadLevels.All.ToDictionary(SheetVocabulary.Normal, level => level, StringComparer.Ordinal);
    private static readonly Dictionary<string, string> SourceNames = LeadSources.All.ToDictionary(SheetVocabulary.Normal, source => source, StringComparer.Ordinal);

    private readonly ILeadRepository _leads;
    private readonly IAccountRepository _accounts;
    private readonly IImportRepository _imports;

    public LeadImportHandler(ILeadRepository leads, IAccountRepository accounts, IImportRepository imports)
    {
        _leads = leads;
        _accounts = accounts;
        _imports = imports;
    }

    public string Kind => ImportKinds.Leads;

    public string RequiredPermission => Permissions.EditLeads;

    public IReadOnlyList<IReadOnlyList<string>> Template { get; } =
    [
        ["Name", "Phone", "Email", "City", "Parent name", "Exam", "Target year", "Level", "Source", "Referred by", "Preferred batch", "Counsellor", "Course fee", "WhatsApp opt-in"],
        ["Rohan Mehta", "9876501234", "rohan.mehta@gmail.com", "Kota", "Sunil Mehta", "JEE Main", "2027", "class-12", "instagram", "", "JEE 2027 · Morning", "Neha Kapoor", "120000", "yes"],
        ["Ananya Singh", "9822012345", "", "Pune", "", "SSC CGL", "", "graduate", "referral", "Priya Nair", "", "Neha Kapoor", "18000", "no"],
    ];

    public string TemplateName => "lead-template";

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
        var account = await _accounts.GetAsync(context.UserId, cancellationToken);
        var saved = await _imports.CommitLeadsAsync(
            context.TenantId,
            context.UserId,
            string.IsNullOrWhiteSpace(account?.FullName) ? "Staff" : account.FullName,
            jobId,
            value.Valid,
            cancellationToken);

        return saved == -2
            ? Errors.ImportPhoneTaken
            : new ImportSaved(saved, value.ErrorRows + value.DuplicateRows);
    }

    // ------------------------------------------------------------------ Checking

    private sealed record Checked(
        int TotalRows,
        int ErrorRows,
        int DuplicateRows,
        IReadOnlyList<ImportErrorRecord> Errors,
        IReadOnlyList<ImportLeadRow> Valid);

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

        var staff = await _leads.ListCounsellorsAsync(context.TenantId, cancellationToken);
        var staffByName = new Dictionary<string, CounsellorRecord>(StringComparer.Ordinal);
        foreach (var person in staff)
        {
            staffByName.TryAdd(SheetVocabulary.Normal(person.FullName), person);
        }

        var importer = staff.FirstOrDefault(person => person.Id == context.UserId);

        var errors = new List<ImportErrorRecord>();
        var failedRows = new HashSet<int>();
        var candidates = new List<ImportLeadRow>();

        for (var i = 1; i < rows.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (SheetColumns.IsBlank(rows[i]))
            {
                continue;
            }

            var rowNumber = i + 1;
            var before = errors.Count;
            var row = CheckRow(rows[i], index, rowNumber, staff, staffByName, importer, errors);
            if (errors.Count > before || row is null)
            {
                failedRows.Add(rowNumber);
                continue;
            }

            candidates.Add(row);
        }

        // A phone number that is a lead already, or that appears twice in the sheet, is skipped.
        var phones = candidates.Select(candidate => candidate.Phone).Distinct().ToList();
        var known = phones.Count == 0
            ? new HashSet<string>(StringComparer.Ordinal)
            : (await _leads.FindByPhonesAsync(context.TenantId, phones, cancellationToken)).Select(lead => lead.Phone).ToHashSet(StringComparer.Ordinal);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var valid = new List<ImportLeadRow>();
        var duplicates = 0;
        foreach (var candidate in candidates)
        {
            if (known.Contains(candidate.Phone) || !seen.Add(candidate.Phone))
            {
                duplicates++;
                continue;
            }

            valid.Add(candidate);
        }

        return new Checked(filled, failedRows.Count, duplicates, errors, valid);
    }

    private static ImportLeadRow? CheckRow(
        IReadOnlyList<string> cells,
        Dictionary<string, int> index,
        int rowNumber,
        IReadOnlyList<CounsellorRecord> staff,
        Dictionary<string, CounsellorRecord> staffByName,
        CounsellorRecord? importer,
        List<ImportErrorRecord> errors)
    {
        var problems = 0;

        void Fail(string column, string message, string fix)
        {
            problems++;
            errors.Add(new ImportErrorRecord { RowNumber = rowNumber, ColumnName = column, Message = message, Fix = fix });
        }

        string Get(string key) => SheetColumns.Cell(cells, index, key);

        var name = Get("name");
        if (name.Length < 2)
        {
            Fail("Name", "The name is empty.", "Write the name of the student or the parent.");
        }
        else if (name.Length > 120)
        {
            Fail("Name", "The name is too long.", "Use at most 120 characters.");
        }

        var phoneText = Get("phone");
        var phone = string.Empty;
        if (phoneText.Length == 0)
        {
            Fail("Phone", "The phone number is empty.", "Write a 10-digit mobile number.");
        }
        else if (!PhoneNumbers.TryNormalize(phoneText, out phone))
        {
            Fail("Phone", $"\"{phoneText}\" is not a mobile number.", "Use 10 digits that start with 6, 7, 8 or 9.");
        }

        var emailText = Get("email");
        var email = string.Empty;
        var emailKey = string.Empty;
        if (emailText.Length > 0 && !EmailNormalizer.TryNormalize(emailText, out email, out emailKey))
        {
            Fail("Email", $"\"{emailText}\" is not an email address.", "Write a full address such as name@gmail.com, or leave it empty.");
        }

        var city = Get("city");
        if (city.Length > 80)
        {
            Fail("City", "The city is too long.", "Use at most 80 characters.");
        }

        var parent = Get("parent");
        if (parent.Length > 120)
        {
            Fail("Parent name", "The name is too long.", "Use at most 120 characters.");
        }

        var examText = Get("exam");
        var examCode = LeadExams.FindCode(examText);
        if (examCode is null)
        {
            Fail(
                "Exam",
                examText.Length > 0 ? $"\"{examText}\" is not an exam we teach." : "The exam is empty.",
                "Use JEE Main, JEE Advanced, NEET UG, UPSC Prelims, SSC CGL or Bank PO.");
        }

        int? targetYear = null;
        var yearText = Get("year");
        if (examCode is not null && LeadExams.RunsEveryYear(examCode) && yearText.Length > 0)
        {
            if (int.TryParse(yearText, NumberStyles.None, CultureInfo.InvariantCulture, out var year) && year is >= 2000 and <= 2100)
            {
                targetYear = year;
            }
            else
            {
                Fail("Target year", $"\"{yearText}\" is not a year.", "Write a year such as 2027, or leave it empty.");
            }
        }

        var levelText = Get("level");
        if (!LevelNames.TryGetValue(SheetVocabulary.Normal(levelText), out var level))
        {
            Fail(
                "Level",
                levelText.Length > 0 ? $"\"{levelText}\" is not a level we know." : "The level is empty.",
                "Use class-11, class-12, dropper or graduate.");
        }

        var sourceText = Get("source");
        if (!SourceNames.TryGetValue(SheetVocabulary.Normal(sourceText), out var source))
        {
            Fail(
                "Source",
                sourceText.Length > 0 ? $"\"{sourceText}\" is not a source we know." : "The source is empty.",
                "Use instagram, facebook, website, walk-in, referral or google.");
        }

        var referredBy = Get("referredBy");
        if (referredBy.Length > 120)
        {
            Fail("Referred by", "The name is too long.", "Use at most 120 characters.");
        }

        var preferredBatch = Get("batch");
        if (preferredBatch.Length > 120)
        {
            Fail("Preferred batch", "The name is too long.", "Use at most 120 characters.");
        }

        var counsellorText = Get("counsellor");
        CounsellorRecord? counsellor = null;
        if (counsellorText.Length == 0)
        {
            counsellor = importer;
            if (counsellor is null)
            {
                Fail("Counsellor", "The counsellor is empty.", "Write the name of the counsellor who will look after this lead.");
            }
        }
        else if (!staffByName.TryGetValue(SheetVocabulary.Normal(counsellorText), out counsellor))
        {
            var guess = DidYouMean.Find(counsellorText, staff.Select(person => person.FullName));
            Fail(
                "Counsellor",
                $"\"{counsellorText}\" is not a counsellor here.",
                guess is not null ? $"Did you mean \"{guess}\"?" : "Use the name of a counsellor or an admin, as on the Staff screen.");
        }

        var feeText = Get("fee");
        var fee = 0m;
        if (feeText.Length == 0)
        {
            Fail("Course fee", "The fee is empty.", "Write the fee in rupees, for example 120000.");
        }
        else if (!TryParseMoney(feeText, out fee))
        {
            Fail("Course fee", $"\"{feeText}\" is not an amount.", "Write the fee in rupees, for example 120000.");
        }
        else if (fee < CrmLimits.MinCourseFee || fee > CrmLimits.MaxCourseFee)
        {
            Fail("Course fee", "The fee is outside the usual range.", "Use a fee between ₹1,000 and ₹5,00,000.");
        }

        var whatsappText = SheetVocabulary.Normal(Get("whatsapp"));
        var whatsapp = false;
        switch (whatsappText)
        {
            case "yes" or "y" or "true" or "1":
                whatsapp = true;
                break;
            case "" or "no" or "n" or "false" or "0":
                break;
            default:
                Fail("WhatsApp opt-in", $"\"{Get("whatsapp")}\" is not yes or no.", "Write yes if the family agreed to get WhatsApp messages, otherwise no.");
                break;
        }

        if (problems > 0 || counsellor is null || examCode is null || level is null || source is null)
        {
            return null;
        }

        var terms = FeeMath.DefaultTerms(FeeMath.Payable(fee, 0m));
        return new ImportLeadRow(
            Guid.CreateVersion7(),
            name,
            phone,
            email,
            emailKey,
            city,
            parent,
            examCode,
            targetYear,
            level,
            source,
            source == LeadSources.Referral ? referredBy : string.Empty,
            preferredBatch,
            counsellor.Id,
            fee,
            terms.AdmissionPayment,
            terms.InstalmentCount,
            whatsapp);
    }

    /// <summary>"120000", "1,20,000" and "₹ 1,20,000.50" are all amounts.</summary>
    private static bool TryParseMoney(string text, out decimal value)
    {
        var cleaned = text.Replace("₹", string.Empty, StringComparison.Ordinal).Replace(",", string.Empty, StringComparison.Ordinal).Trim();
        return decimal.TryParse(cleaned, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)
            && decimal.Round(value, 2) == value;
    }
}
