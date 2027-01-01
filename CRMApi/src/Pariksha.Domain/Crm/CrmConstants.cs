namespace Pariksha.Domain.Crm;

/// <summary>Where a lead is in the admission funnel. The same words as the React app's LeadStage.</summary>
public static class LeadStages
{
    public const string New = "new";
    public const string Contacted = "contacted";
    public const string DemoBooked = "demo-booked";
    public const string Negotiation = "negotiation";
    public const string Admitted = "admitted";
    public const string Lost = "lost";

    /// <summary>In the order of the board.</summary>
    public static readonly IReadOnlyList<string> All = [New, Contacted, DemoBooked, Negotiation, Admitted, Lost];

    /// <summary>New to negotiation: the family can still say yes, so follow-ups matter.</summary>
    public static readonly IReadOnlyList<string> Open = [New, Contacted, DemoBooked, Negotiation];

    public static bool IsValid(string? value) => value is not null && All.Contains(value);

    public static bool IsOpen(string? value) => value is not null && Open.Contains(value);
}

public static class LeadSources
{
    public const string Referral = "referral";

    public static readonly IReadOnlyList<string> All = ["instagram", "facebook", "website", "walk-in", Referral, "google"];

    public static bool IsValid(string? value) => value is not null && All.Contains(value);
}

public static class LeadExams
{
    public static readonly IReadOnlyList<string> Codes = ["jee-main", "jee-advanced", "neet-ug", "upsc-prelims", "ssc-cgl", "bank-po", "ssc-chsl", "bank-clerk", "rrb-ntpc"];

    /// <summary>JEE, NEET and UPSC are prepared for a target year. The SSC, bank and railway exams run all year, so a lead has no target year.</summary>
    public static bool RunsEveryYear(string? examCode) => examCode is not ("ssc-cgl" or "bank-po" or "ssc-chsl" or "bank-clerk" or "rrb-ntpc");

    /// <summary>
    /// The exam code for what a person typed in a sheet. "JEE Main", "jee-main" and "JEEMain" are the same; so are "NEET" and
    /// "NEET UG". Null when it is not an exam we teach.
    /// </summary>
    public static string? FindCode(string? text)
    {
        var letters = new string((text ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        return letters switch
        {
            "jee" or "jeemain" => "jee-main",
            "jeeadvanced" or "advanced" => "jee-advanced",
            "neet" or "neetug" => "neet-ug",
            "upsc" or "upscprelims" => "upsc-prelims",
            "ssc" or "ssccgl" => "ssc-cgl",
            "bank" or "banking" or "bankpo" => "bank-po",
            "chsl" or "sscchsl" => "ssc-chsl",
            "clerk" or "bankclerk" => "bank-clerk",
            "railway" or "rrb" or "ntpc" or "rrbntpc" => "rrb-ntpc",
            _ => null,
        };
    }
}

public static class LeadLevels
{
    public static readonly IReadOnlyList<string> All = ["class-11", "class-12", "dropper", "graduate"];

    public static bool IsValid(string? value) => value is not null && All.Contains(value);
}

public static class LostReasons
{
    public const string Other = "other";

    public static readonly IReadOnlyList<string> All = ["another-institute", "fees-too-high", "not-interested", "unreachable", "moved-city", Other];

    public static bool IsValid(string? value) => value is not null && All.Contains(value);
}

public static class FollowUpKinds
{
    public static readonly IReadOnlyList<string> All = ["call", "chat", "visit", "demo-class"];

    public static bool IsValid(string? value) => value is not null && All.Contains(value);
}

/// <summary>What a line on the lead's timeline is about. The screen writes the sentence from the code and its details.</summary>
public static class LeadEventCodes
{
    public const string Note = "note";
    public const string Call = "call";
}

public static class CallOutcomes
{
    public static readonly IReadOnlyList<string> All = ["spoke", "no-answer", "busy", "wrong-number"];

    public static bool IsValid(string? value) => value is not null && All.Contains(value);
}

/// <summary>The state of a student's fee plan on the fees screen.</summary>
public static class FeeStatuses
{
    public const string PaidInFull = "paid-in-full";
    public const string OnTrack = "on-track";
    public const string DueSoon = "due-soon";
    public const string Overdue = "overdue";

    public static readonly IReadOnlyList<string> All = [PaidInFull, OnTrack, DueSoon, Overdue];

    public static bool IsValid(string? value) => value is not null && All.Contains(value);
}

/// <summary>How money reached the institute outside Razorpay. Online payments are mode "online" in the database.</summary>
public static class PaymentModes
{
    public const string Online = "online";

    public static readonly IReadOnlyList<string> Recorded = ["cash", "upi", "card", "bank-transfer", "cheque"];

    public static bool IsRecorded(string? value) => value is not null && Recorded.Contains(value);
}

public static class PaymentStatuses
{
    public const string Created = "created";
    public const string Paid = "paid";
    public const string Failed = "failed";
    public const string Abandoned = "abandoned";
    public const string Refunded = "refunded";
}

public static class PaymentKinds
{
    public const string Series = "series";
    public const string Fee = "fee";

    /// <summary>A yearly exam plan.</summary>
    public const string Plan = "plan";
}

/// <summary>The kinds of document the institute gives for money received.</summary>
public static class ReceiptTypes
{
    public const string Receipt = "receipt";
    public const string TaxInvoice = "tax-invoice";
    public const string CreditNote = "credit-note";
}

/// <summary>The limits the screens and the database share.</summary>
public static class CrmLimits
{
    public const decimal MinCourseFee = 1000m;
    public const decimal MaxCourseFee = 500000m;
    public const decimal MaxScholarshipPercent = 30m;
    public const int MaxQuoteInstalments = 6;
    public const int NoteMaxLength = 600;
    public const int NoteMinLength = 3;
    public const int MaxCallMinutes = 180;

    /// <summary>A payment is recorded with at most this amount, which is the largest fee the database accepts.</summary>
    public const decimal MaxPayment = 10000000m;
}
