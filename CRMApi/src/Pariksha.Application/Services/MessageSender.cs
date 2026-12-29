using System.Text.Json;
using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Messaging;

namespace Pariksha.Application.Services;

public sealed class MessageSender : IMessageSender
{
    private readonly IMessagingRepository _messages;
    private readonly IWhatsAppProvider _provider;
    private readonly IAccountRepository _accounts;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<SendLeadWhatsAppRequest> _validator;

    public MessageSender(
        IMessagingRepository messages,
        IWhatsAppProvider provider,
        IAccountRepository accounts,
        ICurrentUser currentUser,
        IValidator<SendLeadWhatsAppRequest> validator)
    {
        _messages = messages;
        _provider = provider;
        _accounts = accounts;
        _currentUser = currentUser;
        _validator = validator;
    }

    public async Task<Result<LeadEventDto>> SendToLeadAsync(Guid leadId, SendLeadWhatsAppRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request ??= new SendLeadWhatsAppRequest();
        if (await _validator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var prepared = await _messages.PrepareLeadMessageAsync(tenantId, leadId, request.TemplateId, cancellationToken);
        if (Reject(prepared) is { } rejected)
        {
            return rejected;
        }

        var sent = await SendAsync(tenantId, prepared, cancellationToken);
        if (sent.IsFailure)
        {
            return sent.Error;
        }

        var userName = await ActorNames.GetAsync(_accounts, userId, cancellationToken);
        var recorded = await _messages.RecordMessageAsync(
            tenantId,
            userId,
            userName,
            MessageKinds.Lead,
            prepared.TemplateId!.Value,
            prepared.TemplateName!,
            leadId,
            null,
            prepared.ToPhone!,
            prepared.Body!,
            prepared.Variables ?? "{}",
            sent.Value.ProviderMessageId!,
            sent.Value.Status == WhatsAppSendStatus.Delivered,
            cancellationToken);

        // The lead was removed while the message was on its way. The message did go out, and is kept; there is no timeline to write on.
        return recorded.ToLeadEvent() is { } line ? line.ToDto() : Errors.LeadNotFound;
    }

    public async Task<Result<ReminderResultDto>> SendFeeReminderAsync(Guid studentId, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        var prepared = await _messages.PrepareFeeReminderAsync(tenantId, studentId, cancellationToken);
        if (Reject(prepared) is { } rejected)
        {
            return rejected;
        }

        var sent = await SendAsync(tenantId, prepared, cancellationToken);
        if (sent.IsFailure)
        {
            return sent.Error;
        }

        var userName = await ActorNames.GetAsync(_accounts, userId, cancellationToken);
        await _messages.RecordMessageAsync(
            tenantId,
            userId,
            userName,
            MessageKinds.FeeReminder,
            prepared.TemplateId!.Value,
            prepared.TemplateName!,
            null,
            studentId,
            prepared.ToPhone!,
            prepared.Body!,
            prepared.Variables ?? "{}",
            sent.Value.ProviderMessageId!,
            sent.Value.Status == WhatsAppSendStatus.Delivered,
            cancellationToken);

        return new ReminderResultDto { StudentName = prepared.RecipientName ?? string.Empty, Message = prepared.Body! };
    }

    /// <summary>The reason a message cannot be sent, or null when it can.</summary>
    private static Error? Reject(PreparedMessageRecord prepared) => prepared.Code switch
    {
        "ok" => null,
        "LEAD_NOT_FOUND" => Errors.LeadNotFound,
        "STUDENT_NOT_FOUND" => Errors.FeePlanNotFound,
        "TEMPLATE_NOT_FOUND" => Errors.TemplateNotFound,
        "TEMPLATE_NOT_APPROVED" => Errors.TemplateNotApproved,
        "NO_CONSENT" => Errors.NoConsent,
        "NO_PHONE" => Errors.NoPhone,
        "NOTHING_DUE" => Errors.NothingDue,
        "DETAILS_MISSING" => Errors.MessageDetailsMissing(prepared.Missing ?? []),
        _ => throw new InvalidOperationException($"The routine that prepares a WhatsApp message answered '{prepared.Code}'."),
    };

    /// <summary>
    /// Hands the message to WhatsApp. Nothing is written down unless WhatsApp took it, so a failed send can simply be tried again by the person
    /// at the desk, and the timeline never says "sent" for a message that was not.
    /// </summary>
    private async Task<Result<WhatsAppSendResult>> SendAsync(Guid tenantId, PreparedMessageRecord prepared, CancellationToken cancellationToken)
    {
        var result = await _provider.SendAsync(
            new OutgoingWhatsAppMessage(
                Guid.CreateVersion7(),
                tenantId,
                prepared.ToPhone!,
                prepared.Body!,
                prepared.TemplateName!,
                prepared.ProviderTemplateId,
                MessageVariables.Parse(prepared.Variables)),
            cancellationToken);

        if (!result.IsAccepted)
        {
            return Errors.WhatsAppFailed(result.Status == WhatsAppSendStatus.PermanentFailure
                ? $"WhatsApp did not accept the message: {result.Error}"
                : "WhatsApp is not answering right now. Please try again in a few minutes.");
        }

        return result;
    }
}

/// <summary>The details of a message, kept in the database as a json object and read back as plain strings.</summary>
internal static class MessageVariables
{
    public static IReadOnlyDictionary<string, string> Parse(string? json)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json))
        {
            return values;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return values;
            }

            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() is { } text)
                {
                    values[property.Name] = text;
                }
            }
        }
        catch (JsonException)
        {
            // A damaged value is not worth stopping a message for: the text itself is already filled in.
        }

        return values;
    }
}
