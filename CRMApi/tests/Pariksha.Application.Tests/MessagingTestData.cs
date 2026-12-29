using Pariksha.Application.Abstractions;
using Pariksha.Domain.Messaging;

namespace Pariksha.Application.Tests;

/// <summary>Records and ids shared by the messaging tests.</summary>
internal static class MessagingTestData
{
    public static readonly Guid TemplateId = Guid.Parse("00000000-0000-7000-8000-000000000f01");
    public static readonly Guid CampaignId = Guid.Parse("00000000-0000-7000-8000-000000000f02");
    public static readonly Guid MessageId = Guid.Parse("00000000-0000-7000-8000-000000000f03");
    public static readonly Guid EventId = Guid.Parse("00000000-0000-7000-8000-000000000f04");

    public const string TemplateBody = "Hello [Student name], your fee of [Amount] is due on [Due date]. Please pay at the front desk.";

    public static TemplateRecord Template(string status = TemplateStatuses.Approved, string? rejectionReason = null) => new()
    {
        Id = TemplateId,
        Name = "Fee reminder",
        Body = TemplateBody,
        Variables = ["Student name", "Amount", "Due date"],
        Status = status,
        Purpose = TemplatePurposes.FeeReminder,
        SuggestedAudience = AudienceKeys.OverdueFees,
        UsedCount = 4,
        SubmittedOn = new DateOnly(2026, 12, 1),
        RejectionReason = rejectionReason,
        CreatedAt = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero),
    };

    public static CampaignRecord Campaign(string status = CampaignStatuses.Draft) => new()
    {
        Id = CampaignId,
        Name = "Fee reminder for overdue students",
        TemplateId = TemplateId,
        TemplateName = "Fee reminder",
        AudienceKey = AudienceKeys.OverdueFees,
        Status = status,
        ScheduledAt = new DateTimeOffset(2026, 12, 5, 9, 30, 0, TimeSpan.Zero),
        Recipients = 40,
        Sent = 38,
        Delivered = 30,
        Read = 20,
        Replied = 5,
        Failed = 2,
        Skipped = 3,
    };

    public const string DefaultVariables = """{"Student name":"Rahul Verma","Amount":"₹36,000","Due date":"12 Dec 2026"}""";

    public static PreparedMessageRecord Prepared(string code = "ok", string variables = DefaultVariables) => new()
    {
        Code = code,
        TemplateId = TemplateId,
        TemplateName = "Fee reminder",
        ProviderTemplateId = "fake-1-a-abc",
        RecipientName = "Rahul Verma",
        ToPhone = "9876543210",
        Body = "Hello Rahul Verma, your fee of ₹36,000 is due on 12 Dec 2026. Please pay at the front desk.",
        Variables = variables,
        Missing = [],
    };

    public static ClaimedMessageRecord Claimed(int attempts = 1, Guid? id = null) => new()
    {
        Id = id ?? MessageId,
        TenantId = TestData.TenantId,
        TemplateId = TemplateId,
        TemplateName = "Fee reminder",
        ProviderTemplateId = "fake-1-a-abc",
        ToPhone = "9876543210",
        Body = "Hello Rahul Verma, your fee is due.",
        Variables = """{"Student name":"Rahul Verma"}""",
        Attempts = attempts,
    };
}
