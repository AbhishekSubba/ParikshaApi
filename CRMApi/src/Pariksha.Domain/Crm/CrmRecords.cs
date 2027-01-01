namespace Pariksha.Domain.Crm;

// What the database returns for batches, students, leads, fees and payments. Each class matches one routine's columns,
// in snake_case there and PascalCase here. Nothing in this file is sent to the browser as it is: the Application layer turns
// each one into a DTO the React app understands.

// ------------------------------------------------------------------ Batches and students

/// <summary>A batch with its seat count and averages. From fn_batches_list.</summary>
public sealed class BatchRecord
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Family { get; init; } = string.Empty;
    public string Schedule { get; init; } = string.Empty;
    public string TeacherName { get; init; } = string.Empty;
    public int Seats { get; init; }
    public int SeatsFilled { get; init; }
    public decimal FeePerStudent { get; init; }
    public DateOnly StartsOn { get; init; }
    public decimal AvgAttendance { get; init; }
    public decimal AvgPercentile { get; init; }
}

/// <summary>A series that a batch gives its students. From fn_batches_series.</summary>
public sealed class BatchSeriesRecord
{
    public Guid BatchId { get; init; }
    public Guid SeriesId { get; init; }
    public string Name { get; init; } = string.Empty;
}

/// <summary>A student who joined a batch lately. From fn_batches_recent_students.</summary>
public sealed class BatchStudentRecord
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public DateOnly JoinedOn { get; init; }
}

/// <summary>What happened to one student when they were added to a batch. From fn_batches_add_students.</summary>
public sealed class BatchAddRecord
{
    /// <summary>added, already, not_found, batch_not_found or batch_full.</summary>
    public string Outcome { get; init; } = string.Empty;

    public Guid? StudentId { get; init; }
}

/// <summary>One line of the students table, with the total of the whole filtered list on every line. From fn_students_list.</summary>
public sealed class StudentRowRecord
{
    public long Total { get; init; }
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? Phone { get; init; }
    public string? City { get; init; }
    public Guid? BatchId { get; init; }
    public string? BatchName { get; init; }
    public string[] SeriesNames { get; init; } = [];
    public int TestsTaken { get; init; }
    public decimal? AvgPercentile { get; init; }
    public DateTimeOffset? LastActiveAt { get; init; }
    public string Status { get; init; } = string.Empty;
}

/// <summary>From fn_students_totals.</summary>
public sealed class StudentTotalsRecord
{
    public int Students { get; init; }
    public int ActiveLast7Days { get; init; }
}

// ------------------------------------------------------------------ Leads

/// <summary>A lead as the board and the lead page need it. From fn_leads_list and fn_leads_get (the list leaves the detail columns empty).</summary>
public sealed class LeadRecord
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string City { get; init; } = string.Empty;
    public string? ParentName { get; init; }
    public string? PreferredBatch { get; init; }
    public string? ReferredBy { get; init; }
    public bool WhatsappOptIn { get; init; }
    public string ExamCode { get; init; } = string.Empty;
    public string Family { get; init; } = string.Empty;
    public int? TargetYear { get; init; }
    public string Level { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public string Stage { get; init; } = string.Empty;
    public decimal CourseFee { get; init; }
    public decimal ScholarshipPercent { get; init; }
    public decimal AdmissionPayment { get; init; }
    public int InstalmentCount { get; init; }
    public Guid CounsellorId { get; init; }
    public string CounsellorName { get; init; } = string.Empty;
    public DateTimeOffset? NextFollowUpAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public string? LostReason { get; init; }
    public string? LostNote { get; init; }
    public Guid? AdmittedStudentId { get; init; }
}

/// <summary>A phone number that is already a lead. From fn_leads_find_by_phones.</summary>
public sealed class LeadPhoneRecord
{
    public string Phone { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
}

/// <summary>From fn_leads_create: ok, duplicate_phone (OtherName is the lead that has the number), unknown_exam or counsellor_not_found.</summary>
public sealed class LeadCreateRecord
{
    public string Code { get; init; } = string.Empty;
    public string? OtherName { get; init; }
}

/// <summary>One line of a lead's timeline. Params is a json object kept as text. From fn_leads_events and fn_leads_add_event.</summary>
public sealed class LeadEventRecord
{
    public Guid Id { get; init; }
    public Guid LeadId { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Params { get; init; } = "{}";
    public string? Body { get; init; }
    public DateTimeOffset At { get; init; }
    public string ByName { get; init; } = string.Empty;
}

/// <summary>A person who can look after leads. From fn_counsellors_list.</summary>
public sealed class CounsellorRecord
{
    public Guid Id { get; init; }
    public string FullName { get; init; } = string.Empty;
}

/// <summary>A follow-up with the lead it belongs to. From fn_follow_ups_list.</summary>
public sealed class FollowUpRecord
{
    public Guid Id { get; init; }
    public Guid LeadId { get; init; }
    public string LeadName { get; init; } = string.Empty;
    public string ExamCode { get; init; } = string.Empty;
    public string Family { get; init; } = string.Empty;
    public int? TargetYear { get; init; }
    public string Level { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public DateTimeOffset DueAt { get; init; }
    public string Note { get; init; } = string.Empty;
    public bool Done { get; init; }
    public DateTimeOffset? DoneAt { get; init; }
    public Guid CounsellorId { get; init; }
    public string CounsellorName { get; init; } = string.Empty;
}

/// <summary>From fn_follow_ups_schedule: ok (Id is set), lead_not_found or lead_closed.</summary>
public sealed class FollowUpScheduleRecord
{
    public string Code { get; init; } = string.Empty;
    public Guid? Id { get; init; }
}

/// <summary>From fn_leads_admit.</summary>
public sealed class LeadAdmitRecord
{
    public string Code { get; init; } = string.Empty;
    public Guid? StudentId { get; init; }
}

// ------------------------------------------------------------------ Fees

/// <summary>One student on a fee plan. From fn_fees_list.</summary>
public sealed class FeeRowRecord
{
    public long Total { get; init; }
    public Guid StudentId { get; init; }
    public string StudentName { get; init; } = string.Empty;
    public Guid? BatchId { get; init; }
    public string? BatchName { get; init; }
    public decimal TotalFee { get; init; }
    public decimal Paid { get; init; }
    public decimal Balance { get; init; }
    public int? NextNo { get; init; }
    public decimal? NextAmount { get; init; }
    public DateOnly? NextDueOn { get; init; }
    public string Status { get; init; } = string.Empty;
    public bool WhatsappOptIn { get; init; }
}

/// <summary>The numbers above the fees table. From fn_fees_summary.</summary>
public sealed class FeeSummaryRecord
{
    public int StudentsOnPlans { get; init; }
    public decimal CollectedThisMonth { get; init; }
    public int PaymentsThisMonth { get; init; }
    public decimal DueThisWeek { get; init; }
    public int DueThisWeekStudents { get; init; }
    public decimal Overdue { get; init; }
    public int OverdueStudents { get; init; }
    public decimal TotalBalance { get; init; }
}

/// <summary>From fn_fees_instalments.</summary>
public sealed class InstalmentRecord
{
    public int No { get; init; }
    public decimal Amount { get; init; }
    public decimal PaidAmount { get; init; }
    public DateOnly DueOn { get; init; }
    public DateOnly? PaidOn { get; init; }
    public string Status { get; init; } = string.Empty;
    public string[] ReceiptNumbers { get; init; } = [];
}

/// <summary>Money received for a plan. From fn_fees_payments.</summary>
public sealed class FeePaymentRecord
{
    public Guid PaymentId { get; init; }
    public Guid? ReceiptId { get; init; }
    public string? ReceiptNumber { get; init; }
    public decimal Amount { get; init; }
    public DateOnly PaidOn { get; init; }
    public string Mode { get; init; } = string.Empty;
    public string? Method { get; init; }
    public string? Reference { get; init; }
    public string RecordedBy { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
}

/// <summary>From fn_fees_record_payment: ok, plan_not_found or exceeds_balance (Balance is what is still owed).</summary>
public sealed class FeeRecordResult
{
    public string Code { get; init; } = string.Empty;
    public decimal? Balance { get; init; }
    public Guid? ReceiptId { get; init; }
    public string? ReceiptNumber { get; init; }
}

// ------------------------------------------------------------------ Online payments, receipts and settings

/// <summary>From fn_payments_find.</summary>
public sealed class PaymentLookupRecord
{
    public Guid Id { get; init; }
    public Guid StudentId { get; init; }
    public string Kind { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string Mode { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public Guid? SeriesId { get; init; }
    public Guid? PlanId { get; init; }
    public string? RazorpayOrderId { get; init; }
    public string? RazorpayPaymentId { get; init; }
    public decimal RefundedAmount { get; init; }
}

/// <summary>From fn_payments_mark_paid: ok (NewlyPaid says whether this call did the work), not_found or refunded.</summary>
public sealed class PaymentPaidRecord
{
    public string Code { get; init; } = string.Empty;
    public bool NewlyPaid { get; init; }
    public Guid? ReceiptId { get; init; }
    public string? ReceiptNumber { get; init; }
}

/// <summary>From fn_payments_refund: ok, not_found, not_paid or already_refunded.</summary>
public sealed class RefundRecord
{
    public string Code { get; init; } = string.Empty;
    public string? CreditNoteNumber { get; init; }
}

/// <summary>A line of a student's payment history. From fn_payments_mine.</summary>
public sealed class PaymentHistoryRecord
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string Status { get; init; } = string.Empty;
    public string Method { get; init; } = string.Empty;
    public DateOnly OccurredOn { get; init; }
    public string? Note { get; init; }
    public string? SeriesSlug { get; init; }
    public Guid? ReceiptId { get; init; }
    public string? ReceiptNumber { get; init; }
    public Guid? ExamPlanId { get; init; }
}

/// <summary>A receipt, tax invoice or credit note with everything printed on it. From fn_receipts_get.</summary>
public sealed class ReceiptRecord
{
    public Guid Id { get; init; }
    public Guid PaymentId { get; init; }
    public string DocType { get; init; } = string.Empty;
    public string Number { get; init; } = string.Empty;
    public DateOnly IssuedOn { get; init; }
    public Guid StudentId { get; init; }
    public string StudentName { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public decimal Total { get; init; }
    public decimal Taxable { get; init; }
    public decimal GstRate { get; init; }
    public decimal Cgst { get; init; }
    public decimal Sgst { get; init; }
    public decimal Igst { get; init; }
    public string PlaceOfSupply { get; init; } = string.Empty;
    public string SellerName { get; init; } = string.Empty;
    public string? SellerGstin { get; init; }
    public string SellerAddress { get; init; } = string.Empty;
    public string SellerStateCode { get; init; } = string.Empty;
    public string SacCode { get; init; } = string.Empty;
    public string Mode { get; init; } = string.Empty;
    public string? Method { get; init; }
    public string? Reference { get; init; }

    /// <summary>For a credit note: the number of the receipt it takes back.</summary>
    public string? RelatedNumber { get; init; }
}

/// <summary>A payment in the accountant's ledger. From fn_payments_ledger.</summary>
public sealed class LedgerRecord
{
    public long Total { get; init; }
    public Guid PaymentId { get; init; }
    public Guid? ReceiptId { get; init; }
    public string? ReceiptNumber { get; init; }
    public string? CreditNoteNumber { get; init; }
    public string StudentName { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public decimal Taxable { get; init; }
    public decimal Cgst { get; init; }
    public decimal Sgst { get; init; }
    public decimal Igst { get; init; }
    public string Mode { get; init; } = string.Empty;
    public string? Method { get; init; }
    public string? Reference { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateOnly PaidOn { get; init; }
    public string? RecordedBy { get; init; }
}

/// <summary>One month and document type of the GST summary. From fn_receipts_gst_summary.</summary>
public sealed class GstSummaryRecord
{
    public string Month { get; init; } = string.Empty;
    public string DocType { get; init; } = string.Empty;
    public int Documents { get; init; }
    public decimal Taxable { get; init; }
    public decimal Cgst { get; init; }
    public decimal Sgst { get; init; }
    public decimal Igst { get; init; }
    public decimal Total { get; init; }
}

/// <summary>The institute's Razorpay keys as stored: the secrets are encrypted. From fn_payment_settings_get.</summary>
public sealed class PaymentSettingsRecord
{
    public string RazorpayKeyId { get; init; } = string.Empty;
    public byte[] RazorpayKeySecretEnc { get; init; } = [];
    public byte[] RazorpayWebhookSecretEnc { get; init; } = [];
    public int KeyVersion { get; init; }
    public bool IsLive { get; init; }
    public bool Enabled { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}
