using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Application.Validators;
using Pariksha.Domain.Messaging;

namespace Pariksha.Application.Tests;

public sealed class MessageSenderTests
{
    private static readonly DateTimeOffset SentAt = new(2026, 12, 5, 9, 30, 0, TimeSpan.Zero);

    private readonly IMessagingRepository _messages = Substitute.For<IMessagingRepository>();
    private readonly IWhatsAppProvider _provider = Substitute.For<IWhatsAppProvider>();

    private MessageSender Sender(bool withTenant = true) => new(
        _messages,
        _provider,
        CrmTestData.Accounts(),
        CrmTestData.SignedIn(TestData.AdminId, withTenant ? TestData.TenantId : null),
        new SendLeadWhatsAppRequestValidator());

    private static SendLeadWhatsAppRequest Request() => new() { TemplateId = MessagingTestData.TemplateId };

    private void LeadIsReady(PreparedMessageRecord? prepared = null) =>
        _messages.PrepareLeadMessageAsync(TestData.TenantId, CrmTestData.LeadId, MessagingTestData.TemplateId, Arg.Any<CancellationToken>())
            .Returns(prepared ?? MessagingTestData.Prepared());

    private void StudentIsReady(PreparedMessageRecord? prepared = null) =>
        _messages.PrepareFeeReminderAsync(TestData.TenantId, CrmTestData.StudentId, Arg.Any<CancellationToken>())
            .Returns(prepared ?? MessagingTestData.Prepared());

    private void ProviderAnswers(WhatsAppSendResult result) =>
        _provider.SendAsync(Arg.Any<OutgoingWhatsAppMessage>(), Arg.Any<CancellationToken>()).Returns(result);

    private void RecordingWorks(bool withTimelineLine = true) =>
        _messages.RecordMessageAsync(
                TestData.TenantId,
                TestData.AdminId,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(new RecordedMessageRecord
            {
                MessageId = MessagingTestData.MessageId,
                EventId = withTimelineLine ? MessagingTestData.EventId : null,
                LeadId = withTimelineLine ? CrmTestData.LeadId : null,
                Code = withTimelineLine ? "whatsapp-sent" : null,
                Params = withTimelineLine ? """{"template":"Fee reminder"}""" : null,
                Body = withTimelineLine ? "Hello Rahul Verma, your fee is due." : null,
                At = withTimelineLine ? SentAt : null,
                ByName = withTimelineLine ? "Rajesh Kulkarni" : null,
            });

    private Task NothingWasSent() => _provider.DidNotReceiveWithAnyArgs().SendAsync(default!, default);

    // ---- To a lead ----

    [Fact]
    public async Task A_message_to_a_lead_is_sent_and_written_on_the_timeline()
    {
        LeadIsReady();
        ProviderAnswers(WhatsAppSendResult.Sent("wamid.100"));
        RecordingWorks();

        var result = await Sender().SendToLeadAsync(CrmTestData.LeadId, Request(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MessagingTestData.EventId, result.Value.Id);
        Assert.Equal(CrmTestData.LeadId, result.Value.LeadId);
        Assert.Equal("whatsapp-sent", result.Value.Code);
        Assert.Equal("Rajesh Kulkarni", result.Value.ByName);

        await _provider.Received(1).SendAsync(
            Arg.Is<OutgoingWhatsAppMessage>(message =>
                message.TenantId == TestData.TenantId
                && message.ToPhone == "9876543210"
                && message.TemplateName == "Fee reminder"
                && message.ProviderTemplateId == "fake-1-a-abc"
                && message.Body.StartsWith("Hello Rahul Verma")
                && message.Variables["Student name"] == "Rahul Verma"
                && message.Variables["Amount"] == "₹36,000"),
            Arg.Any<CancellationToken>());

        await _messages.Received(1).RecordMessageAsync(
            TestData.TenantId,
            TestData.AdminId,
            Arg.Is<string>(name => name.Length > 0),
            "lead",
            MessagingTestData.TemplateId,
            "Fee reminder",
            Arg.Is<Guid?>(id => id == CrmTestData.LeadId),
            Arg.Is<Guid?>(id => id == null),
            "9876543210",
            Arg.Is<string>(body => body.StartsWith("Hello Rahul Verma")),
            Arg.Is<string>(json => json.Contains("Student name")),
            "wamid.100",
            Arg.Is<bool>(delivered => !delivered),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_message_that_the_provider_says_reached_the_phone_is_recorded_as_delivered()
    {
        LeadIsReady();
        ProviderAnswers(WhatsAppSendResult.Delivered("wamid.101"));
        RecordingWorks();

        await Sender().SendToLeadAsync(CrmTestData.LeadId, Request(), CancellationToken.None);

        await _messages.Received(1).RecordMessageAsync(
            TestData.TenantId,
            TestData.AdminId,
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<Guid>(),
            Arg.Any<string>(),
            Arg.Any<Guid?>(),
            Arg.Any<Guid?>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            "wamid.101",
            Arg.Is<bool>(delivered => delivered),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_message_to_a_lead_without_an_institute_is_refused()
    {
        var result = await Sender(withTenant: false).SendToLeadAsync(CrmTestData.LeadId, Request(), CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
        await NothingWasSent();
    }

    [Fact]
    public async Task A_message_to_a_lead_needs_a_template()
    {
        var result = await Sender().SendToLeadAsync(CrmTestData.LeadId, new SendLeadWhatsAppRequest(), CancellationToken.None);

        Assert.Contains("templateId", result.Error.Details!.Keys);
        await NothingWasSent();
    }

    [Theory]
    [InlineData("LEAD_NOT_FOUND", "LEAD_NOT_FOUND")]
    [InlineData("TEMPLATE_NOT_FOUND", "TEMPLATE_NOT_FOUND")]
    [InlineData("TEMPLATE_NOT_APPROVED", "TEMPLATE_NOT_APPROVED")]
    [InlineData("NO_CONSENT", "NO_CONSENT")]
    [InlineData("NO_PHONE", "NO_PHONE")]
    public async Task A_lead_that_cannot_be_messaged_says_why_and_nothing_is_sent(string code, string expected)
    {
        LeadIsReady(new PreparedMessageRecord { Code = code });

        var result = await Sender().SendToLeadAsync(CrmTestData.LeadId, Request(), CancellationToken.None);

        Assert.Equal(expected, result.Error.Code);
        await NothingWasSent();
        await _messages.DidNotReceiveWithAnyArgs().RecordMessageAsync(default, default, default!, default!, default, default!, default, default, default!, default!, default!, default!, default, default);
    }

    [Fact]
    public async Task A_template_that_needs_a_detail_the_lead_does_not_have_names_it()
    {
        LeadIsReady(new PreparedMessageRecord { Code = "DETAILS_MISSING", Missing = ["Batch name", "Due date"] });

        var result = await Sender().SendToLeadAsync(CrmTestData.LeadId, Request(), CancellationToken.None);

        Assert.Equal("DETAILS_MISSING", result.Error.Code);
        Assert.Equal(new[] { "Batch name", "Due date" }, result.Error.Details!["template"]);
        await NothingWasSent();
    }

    [Fact]
    public async Task An_answer_nobody_expected_from_the_database_stops_the_send()
    {
        LeadIsReady(new PreparedMessageRecord { Code = "SURPRISE" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => Sender().SendToLeadAsync(CrmTestData.LeadId, Request(), CancellationToken.None));
        await NothingWasSent();
    }

    [Fact]
    public async Task When_the_provider_is_busy_nothing_is_written_down_and_the_person_can_try_again()
    {
        LeadIsReady();
        ProviderAnswers(WhatsAppSendResult.Temporary("rate limit"));

        var result = await Sender().SendToLeadAsync(CrmTestData.LeadId, Request(), CancellationToken.None);

        Assert.Equal("WHATSAPP_PROVIDER_ERROR", result.Error.Code);
        Assert.Equal(ErrorType.BadGateway, result.Error.Type);
        Assert.DoesNotContain("rate limit", result.Error.Message);
        await _messages.DidNotReceiveWithAnyArgs().RecordMessageAsync(default, default, default!, default!, default, default!, default, default, default!, default!, default!, default!, default, default);
    }

    [Fact]
    public async Task When_the_provider_refuses_the_number_the_reason_is_shown()
    {
        LeadIsReady();
        ProviderAnswers(WhatsAppSendResult.Permanent("This number is not on WhatsApp."));

        var result = await Sender().SendToLeadAsync(CrmTestData.LeadId, Request(), CancellationToken.None);

        Assert.Equal("WHATSAPP_PROVIDER_ERROR", result.Error.Code);
        Assert.Contains("This number is not on WhatsApp.", result.Error.Message);
        await _messages.DidNotReceiveWithAnyArgs().RecordMessageAsync(default, default, default!, default!, default, default!, default, default, default!, default!, default!, default!, default, default);
    }

    [Fact]
    public async Task A_lead_removed_while_the_message_was_on_its_way_is_reported_but_the_message_stays_recorded()
    {
        LeadIsReady();
        ProviderAnswers(WhatsAppSendResult.Sent("wamid.102"));
        RecordingWorks(withTimelineLine: false);

        var result = await Sender().SendToLeadAsync(CrmTestData.LeadId, Request(), CancellationToken.None);

        Assert.Equal("LEAD_NOT_FOUND", result.Error.Code);
        await _messages.ReceivedWithAnyArgs(1).RecordMessageAsync(default, default, default!, default!, default, default!, default, default, default!, default!, default!, default!, default, default);
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("[1,2,3]")]
    [InlineData("")]
    public async Task Damaged_values_do_not_stop_a_message_whose_text_is_already_filled_in(string variables)
    {
        LeadIsReady(MessagingTestData.Prepared(variables: variables));
        ProviderAnswers(WhatsAppSendResult.Sent("wamid.103"));
        RecordingWorks();

        var result = await Sender().SendToLeadAsync(CrmTestData.LeadId, Request(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        await _provider.Received(1).SendAsync(
            Arg.Is<OutgoingWhatsAppMessage>(message => message.Variables.Count == 0 && message.Body.StartsWith("Hello Rahul Verma")),
            Arg.Any<CancellationToken>());
    }

    // ---- Fee reminders ----

    [Fact]
    public async Task A_fee_reminder_is_sent_to_the_student_and_the_text_is_shown()
    {
        StudentIsReady();
        ProviderAnswers(WhatsAppSendResult.Delivered("wamid.200"));
        RecordingWorks(withTimelineLine: false);

        var result = await Sender().SendFeeReminderAsync(CrmTestData.StudentId, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Rahul Verma", result.Value.StudentName);
        Assert.StartsWith("Hello Rahul Verma", result.Value.Message);

        await _messages.Received(1).RecordMessageAsync(
            TestData.TenantId,
            TestData.AdminId,
            Arg.Any<string>(),
            "fee-reminder",
            MessagingTestData.TemplateId,
            "Fee reminder",
            Arg.Is<Guid?>(id => id == null),
            Arg.Is<Guid?>(id => id == CrmTestData.StudentId),
            "9876543210",
            Arg.Any<string>(),
            Arg.Any<string>(),
            "wamid.200",
            Arg.Is<bool>(delivered => delivered),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task A_fee_reminder_without_an_institute_is_refused()
    {
        var result = await Sender(withTenant: false).SendFeeReminderAsync(CrmTestData.StudentId, CancellationToken.None);

        Assert.Equal("TENANT_REQUIRED", result.Error.Code);
        await NothingWasSent();
    }

    [Theory]
    [InlineData("STUDENT_NOT_FOUND", "FEE_PLAN_NOT_FOUND")]
    [InlineData("TEMPLATE_NOT_FOUND", "TEMPLATE_NOT_FOUND")]
    [InlineData("TEMPLATE_NOT_APPROVED", "TEMPLATE_NOT_APPROVED")]
    [InlineData("NO_CONSENT", "NO_CONSENT")]
    [InlineData("NO_PHONE", "NO_PHONE")]
    [InlineData("NOTHING_DUE", "NOTHING_DUE")]
    public async Task A_student_who_cannot_be_reminded_says_why_and_nothing_is_sent(string code, string expected)
    {
        StudentIsReady(new PreparedMessageRecord { Code = code });

        var result = await Sender().SendFeeReminderAsync(CrmTestData.StudentId, CancellationToken.None);

        Assert.Equal(expected, result.Error.Code);
        await NothingWasSent();
    }

    [Fact]
    public async Task A_reminder_for_a_student_without_a_due_date_names_the_missing_detail()
    {
        StudentIsReady(new PreparedMessageRecord { Code = "DETAILS_MISSING", Missing = ["Due date"] });

        var result = await Sender().SendFeeReminderAsync(CrmTestData.StudentId, CancellationToken.None);

        Assert.Equal("DETAILS_MISSING", result.Error.Code);
        Assert.Contains("[Due date]", result.Error.Message);
    }

    [Fact]
    public async Task A_reminder_the_provider_would_not_take_is_not_written_down()
    {
        StudentIsReady();
        ProviderAnswers(WhatsAppSendResult.Temporary("busy"));

        var result = await Sender().SendFeeReminderAsync(CrmTestData.StudentId, CancellationToken.None);

        Assert.Equal("WHATSAPP_PROVIDER_ERROR", result.Error.Code);
        await _messages.DidNotReceiveWithAnyArgs().RecordMessageAsync(default, default, default!, default!, default, default!, default, default, default!, default!, default!, default!, default, default);
    }

    [Fact]
    public async Task A_provider_that_throws_is_not_hidden()
    {
        LeadIsReady();
        _provider.SendAsync(Arg.Any<OutgoingWhatsAppMessage>(), Arg.Any<CancellationToken>()).ThrowsAsync(new HttpRequestException("connection reset"));

        await Assert.ThrowsAsync<HttpRequestException>(() => Sender().SendToLeadAsync(CrmTestData.LeadId, Request(), CancellationToken.None));
    }
}
