using System.Text;
using NSubstitute;
using Pariksha.Application.Abstractions;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Tests;

/// <summary>Records and requests for the CRM tests. The clock reads 5 December 2026, 15:00 in India (a Saturday).</summary>
internal static class CrmTestData
{
    public static readonly Guid CounsellorId = Guid.Parse("00000000-0000-7000-8000-0000000000e1");
    public static readonly Guid LeadId = Guid.Parse("00000000-0000-7000-8000-000000000d01");
    public static readonly Guid StudentId = Guid.Parse("00000000-0000-7000-8000-000000000d02");
    public static readonly Guid BatchId = Guid.Parse("00000000-0000-7000-8000-000000000d03");
    public static readonly Guid PaymentId = Guid.Parse("00000000-0000-7000-8000-000000000d04");
    public static readonly Guid SeriesId = Guid.Parse("00000000-0000-7000-8000-000000000d05");

    /// <summary>Midnight at the end of the clock's day in India: 6 December 00:00 +05:30.</summary>
    public static readonly DateTimeOffset EndOfToday = new(2026, 12, 6, 0, 0, 0, TimeSpan.FromMinutes(330));

    public const string KeyId = "rzp_test_AbCdEfGh123456";
    public const string KeySecret = "key-secret-value";
    public const string WebhookSecret = "webhook-secret-value";

    /// <summary>The institute's Razorpay settings, with the secrets "locked" by <see cref="FakeSecretProtector"/>.</summary>
    public static PaymentSettingsRecord PaymentSettings(bool enabled = true, bool withWebhookSecret = true, int keyVersion = 1) => new()
    {
        RazorpayKeyId = KeyId,
        RazorpayKeySecretEnc = Encoding.UTF8.GetBytes(KeySecret),
        RazorpayWebhookSecretEnc = withWebhookSecret ? Encoding.UTF8.GetBytes(WebhookSecret) : Array.Empty<byte>(),
        KeyVersion = keyVersion,
        IsLive = false,
        Enabled = enabled,
        UpdatedAt = new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero),
    };

    public static ICurrentUser SignedIn(Guid userId, Guid? tenantId, string role = Roles.Counsellor)
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(true);
        user.UserId.Returns(userId);
        user.TenantId.Returns(tenantId);
        user.Role.Returns(role);
        return user;
    }

    /// <summary>The account the actor name is read from.</summary>
    public static IAccountRepository Accounts()
    {
        var accounts = Substitute.For<IAccountRepository>();
        accounts.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(TestData.Teacher());
        return accounts;
    }

    public static LeadRecord Lead(
        string stage = LeadStages.New,
        DateTimeOffset? nextFollowUpAt = null,
        decimal courseFee = 108000m,
        decimal scholarshipPercent = 0m,
        decimal admissionPayment = 43000m,
        int instalmentCount = 3,
        Guid? id = null,
        string? email = "rahul.verma@gmail.com",
        DateTimeOffset? createdAt = null,
        string examCode = "jee-main") => new()
        {
            Id = id ?? LeadId,
            Name = "Rahul Verma",
            Phone = "9876543210",
            Email = email,
            City = "Kota",
            WhatsappOptIn = true,
            ExamCode = examCode,
            Family = "jee",
            TargetYear = 2028,
            Level = "class-12",
            Source = "instagram",
            Stage = stage,
            CourseFee = courseFee,
            ScholarshipPercent = scholarshipPercent,
            AdmissionPayment = admissionPayment,
            InstalmentCount = instalmentCount,
            CounsellorId = CounsellorId,
            CounsellorName = "Rajesh Kulkarni",
            NextFollowUpAt = nextFollowUpAt,
            CreatedAt = createdAt ?? new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero),
        };

    public static FollowUpRecord FollowUp(DateTimeOffset dueAt, bool done = false, Guid? id = null, Guid? leadId = null) => new()
    {
        Id = id ?? Guid.NewGuid(),
        LeadId = leadId ?? LeadId,
        LeadName = "Rahul Verma",
        ExamCode = "jee-main",
        Family = "jee",
        TargetYear = 2028,
        Level = "class-12",
        Kind = "call",
        DueAt = dueAt,
        Note = "Ask about the demo class",
        Done = done,
        CounsellorId = CounsellorId,
        CounsellorName = "Rajesh Kulkarni",
    };

    public static FeeRowRecord FeeRow(decimal total = 108000m, decimal paid = 43000m, string status = FeeStatuses.OnTrack, Guid? studentId = null) => new()
    {
        Total = 1,
        StudentId = studentId ?? StudentId,
        StudentName = "Ananya Iyer",
        BatchId = BatchId,
        BatchName = "JEE 2027 · Kota",
        TotalFee = total,
        Paid = paid,
        Balance = total - paid,
        NextNo = 2,
        NextAmount = 32500m,
        NextDueOn = new DateOnly(2027, 1, 15),
        Status = status,
        WhatsappOptIn = true,
    };

    public static PaymentLookupRecord PaymentRow(
        string status = PaymentStatuses.Created,
        string kind = PaymentKinds.Series,
        string mode = PaymentModes.Online,
        decimal amount = 1180m,
        string? orderId = "order_Nx1",
        string? razorpayPaymentId = null,
        Guid? studentId = null) => new()
        {
            Id = PaymentId,
            StudentId = studentId ?? StudentId,
            Kind = kind,
            Status = status,
            Mode = mode,
            Amount = amount,
            SeriesId = kind == PaymentKinds.Series ? SeriesId : null,
            RazorpayOrderId = orderId,
            RazorpayPaymentId = razorpayPaymentId,
        };
}

/// <summary>A protector that "locks" a secret by turning it into bytes. The real one is tested with its own keys.</summary>
internal sealed class FakeSecretProtector : ISecretProtector
{
    public int CurrentVersion { get; set; } = 1;

    public byte[] Protect(string plain) => Encoding.UTF8.GetBytes(plain);

    public string Unprotect(byte[] protectedBytes, int keyVersion) => Encoding.UTF8.GetString(protectedBytes);
}
