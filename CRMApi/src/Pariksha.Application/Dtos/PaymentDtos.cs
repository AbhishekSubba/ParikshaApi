using System.Text.Json.Serialization;

namespace Pariksha.Application.Dtos;

// Online payments through the institute's own Razorpay account, receipts and tax invoices, the accountant's ledger, and the keys.

/// <summary>POST /me/checkout: what the student wants to pay for.</summary>
public sealed record CheckoutRequest
{
    /// <summary>series, fee or plan.</summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>For a series: its address.</summary>
    public string? SeriesSlug { get; init; }

    /// <summary>For a yearly exam plan: its id.</summary>
    public Guid? PlanId { get; init; }

    /// <summary>For a series or a yearly plan.</summary>
    public string? CouponCode { get; init; }

    /// <summary>For the course fee: how much to pay now, up to the balance. Left out for the next instalment.</summary>
    public decimal? Amount { get; init; }
}

/// <summary>What the Razorpay checkout window needs. The student's browser opens it with these values.</summary>
public sealed record CheckoutDto
{
    public Guid PaymentId { get; init; }

    /// <summary>Razorpay's order id.</summary>
    public string OrderId { get; init; } = string.Empty;

    /// <summary>The institute's public key id, not the secret.</summary>
    public string KeyId { get; init; } = string.Empty;

    /// <summary>In rupees, for showing.</summary>
    public decimal Amount { get; init; }

    /// <summary>In paise, as Razorpay wants it.</summary>
    public long AmountPaise { get; init; }

    public string Currency { get; init; } = "INR";

    /// <summary>The institute's name for the checkout window.</summary>
    public string Name { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;
    public CheckoutPrefillDto Prefill { get; init; } = new();
}

public sealed record CheckoutPrefillDto
{
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
}

/// <summary>POST /me/checkout/verify: what Razorpay's checkout window hands back after the student pays.</summary>
public sealed record VerifyPaymentRequest
{
    public Guid PaymentId { get; init; }
    public string RazorpayOrderId { get; init; } = string.Empty;
    public string RazorpayPaymentId { get; init; } = string.Empty;
    public string RazorpaySignature { get; init; } = string.Empty;
}

/// <summary>POST /me/checkout/failed: the student closed the window or the payment failed.</summary>
public sealed record PaymentFailedRequest
{
    public Guid PaymentId { get; init; }
    public string? Reason { get; init; }
}

public sealed record PaymentResultDto
{
    public Guid PaymentId { get; init; }

    /// <summary>paid when the money is confirmed.</summary>
    public string Status { get; init; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ReceiptId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ReceiptNumber { get; init; }
}

/// <summary>A line of the student's payment history. The same shape as the React app's Payment, with the receipt added.</summary>
public sealed record PaymentDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public decimal Amount { get; init; }

    /// <summary>paid, failed, refunded or pending.</summary>
    public string Status { get; init; } = string.Empty;

    public string Method { get; init; } = string.Empty;
    public DateOnly PaidAt { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SeriesSlug { get; init; }

    /// <summary>For a yearly exam plan.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ExamPlanId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ReceiptId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ReceiptNumber { get; init; }
}

// ------------------------------------------------------------------ Receipts and the ledger

public sealed record ReceiptSellerDto
{
    public string Name { get; init; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Gstin { get; init; }

    public string Address { get; init; } = string.Empty;
    public string StateCode { get; init; } = string.Empty;
    public string SacCode { get; init; } = string.Empty;
}

/// <summary>A receipt, tax invoice or credit note. Amounts are in rupees; for a GST document the total includes the tax.</summary>
public sealed record ReceiptDto
{
    public Guid Id { get; init; }

    /// <summary>receipt, tax-invoice or credit-note.</summary>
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
    public ReceiptSellerDto Seller { get; init; } = new();

    /// <summary>online, cash, upi, card, bank-transfer or cheque.</summary>
    public string Mode { get; init; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Method { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Reference { get; init; }

    /// <summary>For a credit note: the receipt it takes back.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RelatedNumber { get; init; }
}

/// <summary>A payment in the ledger.</summary>
public sealed record LedgerEntryDto
{
    public Guid PaymentId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ReceiptId { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ReceiptNumber { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CreditNoteNumber { get; init; }

    public string StudentName { get; init; } = string.Empty;

    /// <summary>series, fee or plan.</summary>
    public string Kind { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public decimal Taxable { get; init; }
    public decimal Cgst { get; init; }
    public decimal Sgst { get; init; }
    public decimal Igst { get; init; }
    public string Mode { get; init; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Method { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Reference { get; init; }

    /// <summary>paid or refunded.</summary>
    public string Status { get; init; } = string.Empty;

    public DateOnly PaidOn { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RecordedBy { get; init; }
}

public sealed record LedgerPageDto
{
    public IReadOnlyList<LedgerEntryDto> Items { get; init; } = [];
    public long Total { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
}

/// <summary>The query string of GET /crm/payments and /crm/payments/export.</summary>
public sealed class LedgerQuery
{
    /// <summary>The first day, "2026-04-01". The first of this month when left out.</summary>
    public DateOnly? From { get; set; }

    /// <summary>The last day, inclusive. Today when left out.</summary>
    public DateOnly? To { get; set; }

    /// <summary>series, fee or plan.</summary>
    public string? Kind { get; set; }

    /// <summary>paid or refunded.</summary>
    public string? Status { get; set; }

    public string? Search { get; set; }
    public int? Page { get; set; }
    public int? PageSize { get; set; }
}

public sealed record GstSummaryRowDto
{
    /// <summary>"2026-12".</summary>
    public string Month { get; init; } = string.Empty;

    public string DocType { get; init; } = string.Empty;
    public int Documents { get; init; }
    public decimal Taxable { get; init; }
    public decimal Cgst { get; init; }
    public decimal Sgst { get; init; }
    public decimal Igst { get; init; }
    public decimal Total { get; init; }
}

/// <summary>GET /crm/payments/gst-summary. Credit notes are listed as their own type; take them off the invoices when filing.</summary>
public sealed record GstSummaryDto
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public IReadOnlyList<GstSummaryRowDto> Rows { get; init; } = [];
}

/// <summary>POST /crm/payments/{id}/refund</summary>
public sealed record RefundRequest
{
    public string? Reason { get; init; }
}

public sealed record RefundResultDto
{
    public string CreditNoteNumber { get; init; } = string.Empty;
}

// ------------------------------------------------------------------ The institute's Razorpay keys

/// <summary>GET and PUT /crm/payment-settings. The secrets are never sent back: only whether they are set.</summary>
public sealed record PaymentSettingsDto
{
    public string KeyId { get; init; } = string.Empty;
    public bool KeySecretSet { get; init; }
    public bool WebhookSecretSet { get; init; }

    /// <summary>True for a live key (rzp_live_...), false for a test key.</summary>
    public bool IsLive { get; init; }

    /// <summary>Whether students can pay online.</summary>
    public bool Enabled { get; init; }

    /// <summary>The address to paste into Razorpay's dashboard under Webhooks.</summary>
    public string WebhookUrl { get; init; } = string.Empty;

    public bool Configured { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? UpdatedAt { get; init; }
}

public sealed record UpdatePaymentSettingsRequest
{
    public string KeyId { get; init; } = string.Empty;

    /// <summary>Leave out to keep the saved secret.</summary>
    public string? KeySecret { get; init; }

    /// <summary>Leave out to keep the saved secret.</summary>
    public string? WebhookSecret { get; init; }

    public bool Enabled { get; init; }
}
