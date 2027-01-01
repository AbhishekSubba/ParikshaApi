using System.Text.Json;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Crm;

namespace Pariksha.Application.Mapping;

/// <summary>Turns what the database returns for batches, students, leads, fees and payments into what the React app reads.</summary>
public static class CrmMappers
{
    // ------------------------------------------------------------------ Batches and students

    public static BatchDto ToDto(this BatchRecord batch) => new()
    {
        Id = batch.Id,
        Name = batch.Name,
        Exam = batch.Family,
        Schedule = batch.Schedule,
        TeacherName = batch.TeacherName,
        SeatsFilled = batch.SeatsFilled,
        Seats = batch.Seats,
        FeePerStudent = batch.FeePerStudent,
        StartsOn = batch.StartsOn,
        AvgAttendance = batch.AvgAttendance,
        AvgPercentile = batch.AvgPercentile,
    };

    public static BatchDetailDto ToDetailDto(this BatchRecord batch, IEnumerable<BatchSeriesRecord> series, IEnumerable<BatchStudentRecord> recent) => new()
    {
        Id = batch.Id,
        Name = batch.Name,
        Exam = batch.Family,
        Schedule = batch.Schedule,
        TeacherName = batch.TeacherName,
        SeatsFilled = batch.SeatsFilled,
        Seats = batch.Seats,
        FeePerStudent = batch.FeePerStudent,
        StartsOn = batch.StartsOn,
        AvgAttendance = batch.AvgAttendance,
        AvgPercentile = batch.AvgPercentile,
        Series = series.Select(item => new BatchSeriesDto { Id = item.SeriesId, Name = item.Name }).ToList(),
        RecentStudents = recent.Select(item => new BatchStudentDto { Id = item.Id, Name = item.FullName, JoinedOn = item.JoinedOn }).ToList(),
    };

    public static StudentDto ToDto(this StudentRowRecord student) => new()
    {
        Id = student.Id,
        Name = student.FullName,
        Email = student.Email,
        Phone = student.Phone ?? string.Empty,
        City = student.City ?? string.Empty,
        BatchId = student.BatchId,
        BatchName = student.BatchName,
        SeriesNames = student.SeriesNames,
        TestsTaken = student.TestsTaken,
        AvgPercentile = student.AvgPercentile,
        LastActiveAt = student.LastActiveAt,
        Status = student.Status,
    };

    // ------------------------------------------------------------------ Leads

    public static LeadInterestDto ToInterest(this LeadRecord lead) => new()
    {
        ProgramId = lead.ExamCode,
        TargetYear = lead.TargetYear,
        Level = lead.Level,
    };

    public static LeadSummaryDto ToSummaryDto(this LeadRecord lead) => new()
    {
        Id = lead.Id,
        Name = lead.Name,
        PhoneMasked = PhoneNumbers.Mask(lead.Phone),
        Interest = lead.ToInterest(),
        Exam = lead.Family,
        Source = lead.Source,
        Stage = lead.Stage,
        Payable = FeeMath.Payable(lead.CourseFee, lead.ScholarshipPercent),
        CounsellorId = lead.CounsellorId,
        CounsellorName = lead.CounsellorName,
        NextFollowUpAt = lead.NextFollowUpAt,
        CreatedAt = lead.CreatedAt,
        LostReason = lead.LostReason,
        LostNote = lead.LostNote,
    };

    public static FeeQuoteDto ToQuote(this LeadRecord lead, DateOnly today)
    {
        var payable = FeeMath.Payable(lead.CourseFee, lead.ScholarshipPercent);
        return new FeeQuoteDto
        {
            CourseFee = lead.CourseFee,
            ScholarshipPercent = lead.ScholarshipPercent,
            Payable = payable,
            AdmissionPayment = lead.AdmissionPayment,
            InstalmentCount = lead.InstalmentCount,
            Schedule = FeeMath.Schedule(payable, lead.AdmissionPayment, lead.InstalmentCount, today)
                .Select(part => new QuoteInstalmentDto { No = part.No, Amount = part.Amount, DueOn = part.DueOn })
                .ToList(),
        };
    }

    public static LeadDetailDto ToDetailDto(this LeadRecord lead, FollowUpRecord? next, DateOnly today) => new()
    {
        Id = lead.Id,
        Name = lead.Name,
        PhoneMasked = PhoneNumbers.Mask(lead.Phone),
        Interest = lead.ToInterest(),
        Exam = lead.Family,
        Source = lead.Source,
        Stage = lead.Stage,
        Payable = FeeMath.Payable(lead.CourseFee, lead.ScholarshipPercent),
        CounsellorId = lead.CounsellorId,
        CounsellorName = lead.CounsellorName,
        NextFollowUpAt = lead.NextFollowUpAt,
        CreatedAt = lead.CreatedAt,
        LostReason = lead.LostReason,
        LostNote = lead.LostNote,
        Email = lead.Email,
        City = lead.City,
        ParentName = lead.ParentName,
        PreferredBatch = lead.PreferredBatch,
        ReferredBy = lead.ReferredBy,
        WhatsappOptIn = lead.WhatsappOptIn,
        Quote = lead.ToQuote(today),
        NextFollowUp = next?.ToDto(),
        StudentId = lead.AdmittedStudentId,
    };

    public static FollowUpDto ToDto(this FollowUpRecord followUp) => new()
    {
        Id = followUp.Id,
        LeadId = followUp.LeadId,
        LeadName = followUp.LeadName,
        Interest = new LeadInterestDto { ProgramId = followUp.ExamCode, TargetYear = followUp.TargetYear, Level = followUp.Level },
        Kind = followUp.Kind,
        DueAt = followUp.DueAt,
        Note = followUp.Note,
        Done = followUp.Done,
        DoneAt = followUp.DoneAt,
        CounsellorId = followUp.CounsellorId,
        CounsellorName = followUp.CounsellorName,
    };

    public static LeadEventDto ToDto(this LeadEventRecord item) => new()
    {
        Id = item.Id,
        LeadId = item.LeadId,
        Code = item.Code,
        Params = ParseParams(item.Params),
        Text = item.Body,
        At = item.At,
        ByName = item.ByName,
    };

    /// <summary>The details of a timeline line: a json object of strings and numbers. Anything else is left out.</summary>
    public static IReadOnlyDictionary<string, object> ParseParams(string? json)
    {
        var result = new Dictionary<string, object>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json))
        {
            return result;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                switch (property.Value.ValueKind)
                {
                    case JsonValueKind.String:
                        result[property.Name] = property.Value.GetString() ?? string.Empty;
                        break;
                    case JsonValueKind.Number when property.Value.TryGetInt64(out var whole):
                        result[property.Name] = whole;
                        break;
                    case JsonValueKind.Number:
                        result[property.Name] = property.Value.GetDecimal();
                        break;
                }
            }
        }
        catch (JsonException)
        {
            // Params are written by our own routines. If one is damaged, the line still shows without details.
        }

        return result;
    }

    /// <summary>The json the database stores for a line's details: strings and numbers only.</summary>
    public static string ToParamsJson(IReadOnlyDictionary<string, object> values) => JsonSerializer.Serialize(values);

    // ------------------------------------------------------------------ Fees

    public static FeeRowDto ToDto(this FeeRowRecord row) => new()
    {
        StudentId = row.StudentId,
        StudentName = row.StudentName,
        BatchId = row.BatchId,
        BatchName = row.BatchName ?? string.Empty,
        TotalFee = row.TotalFee,
        Paid = row.Paid,
        Balance = row.Balance,
        Next = row is { NextNo: { } no, NextAmount: { } amount, NextDueOn: { } dueOn }
            ? new NextInstalmentDto { No = no, Amount = amount, DueOn = dueOn }
            : null,
        Status = row.Status,
        WhatsappOptIn = row.WhatsappOptIn,
    };

    public static FeePlanDto ToPlanDto(this FeeRowRecord row, IEnumerable<InstalmentRecord> instalments, IEnumerable<FeePaymentRecord> payments) => new()
    {
        StudentId = row.StudentId,
        StudentName = row.StudentName,
        BatchId = row.BatchId,
        BatchName = row.BatchName ?? string.Empty,
        TotalFee = row.TotalFee,
        Paid = row.Paid,
        Balance = row.Balance,
        Next = row is { NextNo: { } no, NextAmount: { } amount, NextDueOn: { } dueOn }
            ? new NextInstalmentDto { No = no, Amount = amount, DueOn = dueOn }
            : null,
        Status = row.Status,
        WhatsappOptIn = row.WhatsappOptIn,
        Instalments = instalments.Select(item => new InstalmentDto
        {
            No = item.No,
            Amount = item.Amount,
            PaidAmount = item.PaidAmount,
            DueOn = item.DueOn,
            PaidOn = item.PaidOn,
            ReceiptNos = item.ReceiptNumbers,
            Status = item.Status,
        }).ToList(),
        Payments = payments.Select(item => new FeePaymentDto
        {
            PaymentId = item.PaymentId,
            ReceiptId = item.ReceiptId,
            ReceiptNo = item.ReceiptNumber ?? string.Empty,
            Amount = item.Amount,
            PaidOn = item.PaidOn,
            Mode = item.Mode == PaymentModes.Online ? (item.Method ?? "online") : item.Mode,
            Reference = item.Reference,
            RecordedBy = item.RecordedBy,
            Status = item.Status,
        }).ToList(),
    };

    public static FeeSummaryDto ToDto(this FeeSummaryRecord summary) => new()
    {
        StudentsOnPlans = summary.StudentsOnPlans,
        CollectedThisMonth = summary.CollectedThisMonth,
        PaymentsThisMonth = summary.PaymentsThisMonth,
        DueThisWeek = summary.DueThisWeek,
        DueThisWeekStudents = summary.DueThisWeekStudents,
        Overdue = summary.Overdue,
        OverdueStudents = summary.OverdueStudents,
        TotalBalance = summary.TotalBalance,
    };

    // ------------------------------------------------------------------ Payments and receipts

    /// <summary>The five states of the database become the four of the screens: waiting is pending, and an order nobody paid failed.</summary>
    public static PaymentDto ToDto(this PaymentHistoryRecord payment) => new()
    {
        Id = payment.Id,
        Title = payment.Title,
        Amount = payment.Amount,
        Status = payment.Status switch
        {
            PaymentStatuses.Created => "pending",
            PaymentStatuses.Abandoned => "failed",
            var other => other,
        },
        Method = payment.Method,
        PaidAt = payment.OccurredOn,
        Note = payment.Status == PaymentStatuses.Abandoned ? "The payment was not completed." : payment.Note,
        SeriesSlug = payment.SeriesSlug,
        ExamPlanId = payment.ExamPlanId,
        ReceiptId = payment.ReceiptId,
        ReceiptNumber = payment.ReceiptNumber,
    };

    public static ReceiptDto ToDto(this ReceiptRecord receipt) => new()
    {
        Id = receipt.Id,
        DocType = receipt.DocType,
        Number = receipt.Number,
        IssuedOn = receipt.IssuedOn,
        StudentId = receipt.StudentId,
        StudentName = receipt.StudentName,
        Description = receipt.Description,
        Total = receipt.Total,
        Taxable = receipt.Taxable,
        GstRate = receipt.GstRate,
        Cgst = receipt.Cgst,
        Sgst = receipt.Sgst,
        Igst = receipt.Igst,
        PlaceOfSupply = receipt.PlaceOfSupply,
        Seller = new ReceiptSellerDto
        {
            Name = receipt.SellerName,
            Gstin = receipt.SellerGstin,
            Address = receipt.SellerAddress,
            StateCode = receipt.SellerStateCode,
            SacCode = receipt.SacCode,
        },
        Mode = receipt.Mode,
        Method = receipt.Method,
        Reference = receipt.Reference,
        RelatedNumber = receipt.RelatedNumber,
    };

    public static LedgerEntryDto ToDto(this LedgerRecord entry) => new()
    {
        PaymentId = entry.PaymentId,
        ReceiptId = entry.ReceiptId,
        ReceiptNumber = entry.ReceiptNumber,
        CreditNoteNumber = entry.CreditNoteNumber,
        StudentName = entry.StudentName,
        Kind = entry.Kind,
        Description = entry.Description,
        Amount = entry.Amount,
        Taxable = entry.Taxable,
        Cgst = entry.Cgst,
        Sgst = entry.Sgst,
        Igst = entry.Igst,
        Mode = entry.Mode,
        Method = entry.Method,
        Reference = entry.Reference,
        Status = entry.Status,
        PaidOn = entry.PaidOn,
        RecordedBy = entry.RecordedBy,
    };

    public static GstSummaryRowDto ToDto(this GstSummaryRecord row) => new()
    {
        Month = row.Month,
        DocType = row.DocType,
        Documents = row.Documents,
        Taxable = row.Taxable,
        Cgst = row.Cgst,
        Sgst = row.Sgst,
        Igst = row.Igst,
        Total = row.Total,
    };
}
