using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

// Fees: the students table, one student's plan, and the payments the front desk writes down. The shapes of the React app's types/fees.ts.

public sealed record NextInstalmentDto
{
    public int No { get; init; }

    /// <summary>What is still to pay on this instalment.</summary>
    public decimal Amount { get; init; }

    public DateOnly DueOn { get; init; }
}

/// <summary>One line of the fees table.</summary>
public record FeeRowDto
{
    public Guid StudentId { get; init; }
    public string StudentName { get; init; } = string.Empty;
    public Guid? BatchId { get; init; }
    public string BatchName { get; init; } = string.Empty;
    public decimal TotalFee { get; init; }
    public decimal Paid { get; init; }
    public decimal Balance { get; init; }
    public NextInstalmentDto? Next { get; init; }

    /// <summary>paid-in-full, on-track, due-soon or overdue.</summary>
    public string Status { get; init; } = string.Empty;

    public bool WhatsappOptIn { get; init; }
}

public sealed record InstalmentDto
{
    public int No { get; init; }
    public decimal Amount { get; init; }

    /// <summary>How much of this instalment has been paid. A part payment leaves the instalment open.</summary>
    public decimal PaidAmount { get; init; }

    public DateOnly DueOn { get; init; }

    /// <summary>The day the instalment was cleared.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? PaidOn { get; init; }

    public IReadOnlyList<string> ReceiptNos { get; init; } = [];

    /// <summary>paid, overdue, due-soon or upcoming.</summary>
    public string Status { get; init; } = string.Empty;
}

public sealed record FeePaymentDto
{
    public Guid PaymentId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ReceiptId { get; init; }

    public string ReceiptNo { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public DateOnly PaidOn { get; init; }

    /// <summary>cash, upi, card, bank-transfer or cheque. A payment made through Razorpay shows its own method as the mode.</summary>
    public string Mode { get; init; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Reference { get; init; }

    public string RecordedBy { get; init; } = string.Empty;

    /// <summary>paid, or refunded when the money was given back.</summary>
    public string Status { get; init; } = string.Empty;
}

/// <summary>GET /crm/fees/{studentId}</summary>
public sealed record FeePlanDto : FeeRowDto
{
    public IReadOnlyList<InstalmentDto> Instalments { get; init; } = [];
    public IReadOnlyList<FeePaymentDto> Payments { get; init; } = [];
}

public sealed record FeeSummaryDto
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

public sealed record BatchOptionDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
}

/// <summary>GET /crm/fees. A page of students, the numbers for everyone on a plan, and the batches to filter by.</summary>
public sealed record FeePageDto
{
    public IReadOnlyList<FeeRowDto> Items { get; init; } = [];
    public long Total { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public FeeSummaryDto Summary { get; init; } = new();
    public IReadOnlyList<BatchOptionDto> Batches { get; init; } = [];
}

/// <summary>The query string of GET /crm/fees and /crm/fees/export.</summary>
public sealed class FeeQuery
{
    public Guid? BatchId { get; set; }
    public string? Status { get; set; }
    public string? Search { get; set; }
    public int? Page { get; set; }
    public int? PageSize { get; set; }
}

/// <summary>POST /crm/fees/{studentId}/payments</summary>
public sealed record RecordPaymentRequest
{
    public decimal Amount { get; init; }

    /// <summary>cash, upi, card, bank-transfer or cheque.</summary>
    public string Mode { get; init; } = string.Empty;

    public DateOnly? PaidOn { get; init; }

    /// <summary>UPI reference, cheque number or bank reference.</summary>
    public string? Reference { get; init; }
}
