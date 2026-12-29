namespace Pariksha.Domain.Messaging;

/// <summary>Where a template is with WhatsApp. The same words as the React app's TemplateStatus.</summary>
public static class TemplateStatuses
{
    public const string Approved = "approved";
    public const string InReview = "in-review";
    public const string Rejected = "rejected";

    public static readonly IReadOnlyList<string> All = [Approved, InReview, Rejected];

    public static bool IsValid(string? value) => value is not null && All.Contains(value);
}

/// <summary>A job the application does with a template of its own.</summary>
public static class TemplatePurposes
{
    /// <summary>The text the "Send reminder" button on the Fees screen sends.</summary>
    public const string FeeReminder = "fee-reminder";
}

/// <summary>The words a template may carry in square brackets. Each is filled from the person's record.</summary>
public static class TemplateVariables
{
    public const string StudentName = "Student name";
    public const string Amount = "Amount";
    public const string BatchName = "Batch name";
    public const string DueDate = "Due date";
    public const string TestName = "Test name";
    public const string TestTime = "Test time";

    public static readonly IReadOnlyList<string> All = [StudentName, Amount, BatchName, DueDate, TestName, TestTime];

    public static bool IsKnown(string? name) => name is not null && All.Contains(name);
}

/// <summary>The status of a campaign in the database. The API shows "sending" as "sent": it has gone out, and the numbers keep filling in.</summary>
public static class CampaignStatuses
{
    public const string Draft = "draft";
    public const string Scheduled = "scheduled";
    public const string Sending = "sending";
    public const string Sent = "sent";
    public const string Cancelled = "cancelled";

    /// <summary>What the React app's CampaignStatus knows: sent, scheduled or draft.</summary>
    public static string ToApi(string? status) => status switch
    {
        Draft => Draft,
        Scheduled => Scheduled,
        _ => Sent,
    };
}

/// <summary>When a campaign goes out, as the request says it.</summary>
public static class CampaignTimings
{
    public const string Now = "now";
    public const string Later = "later";
    public const string Draft = "draft";

    public static readonly IReadOnlyList<string> All = [Now, Later, Draft];

    public static bool IsValid(string? value) => value is not null && All.Contains(value);

    /// <summary>A campaign set for later must be at least this far ahead, so there is time to change one's mind.</summary>
    public static readonly TimeSpan MinimumLead = TimeSpan.FromMinutes(5);

    /// <summary>... and not more than this far, because a template can change a lot in a year.</summary>
    public static readonly TimeSpan MaximumLead = TimeSpan.FromDays(180);
}

/// <summary>The groups a campaign can go to: "overdue-fees", "all-students" or "batch:&lt;id&gt;".</summary>
public static class AudienceKeys
{
    public const string OverdueFees = "overdue-fees";
    public const string AllStudents = "all-students";
    public const string BatchPrefix = "batch:";

    public static string ForBatch(Guid batchId) => BatchPrefix + batchId.ToString("D");

    /// <summary>True for one of the two fixed groups, or for "batch:" followed by a batch id.</summary>
    public static bool IsValid(string? key) =>
        key is OverdueFees or AllStudents || TryGetBatchId(key, out _);

    public static bool TryGetBatchId(string? key, out Guid batchId)
    {
        batchId = Guid.Empty;
        if (key is null
            || !key.StartsWith(BatchPrefix, StringComparison.Ordinal)
            || !Guid.TryParseExact(key.AsSpan(BatchPrefix.Length), "D", out batchId))
        {
            return false;
        }

        // The database accepts the lower-case form only, so a key in capitals is not a key.
        return string.Equals(key, ForBatch(batchId), StringComparison.Ordinal);
    }
}

/// <summary>Why a message was sent.</summary>
public static class MessageKinds
{
    public const string Campaign = "campaign";
    public const string Lead = "lead";
    public const string FeeReminder = "fee-reminder";
}

/// <summary>What the worker writes down about a message it took. The words fn_wa_messages_finish knows.</summary>
public static class MessageOutcomes
{
    public const string Sent = "sent";
    public const string Delivered = "delivered";
    public const string Retry = "retry";
    public const string Failed = "failed";
}

/// <summary>What WhatsApp can tell us later about a message: the words fn_wa_status_apply knows.</summary>
public static class DeliveryReports
{
    public const string Delivered = "delivered";
    public const string Read = "read";
    public const string Failed = "failed";

    public static bool IsValid(string? value) => value is Delivered or Read or Failed;
}
