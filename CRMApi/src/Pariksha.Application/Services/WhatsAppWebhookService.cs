using System.Text.Json;
using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Messaging;

namespace Pariksha.Application.Services;

public sealed class WhatsAppWebhookService : IWhatsAppWebhookService
{
    /// <summary>The most events one call may carry. The provider batches; a bigger body is not a batch.</summary>
    public const int MaxEvents = 500;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IMessagingRepository _messages;
    private readonly ITenantRepository _tenants;
    private readonly IClock _clock;
    private readonly MessagingSettings _settings;
    private readonly ILogger<WhatsAppWebhookService> _logger;

    public WhatsAppWebhookService(
        IMessagingRepository messages,
        ITenantRepository tenants,
        IClock clock,
        MessagingSettings settings,
        ILogger<WhatsAppWebhookService> logger)
    {
        _messages = messages;
        _tenants = tenants;
        _clock = clock;
        _settings = settings;
        _logger = logger;
    }

    public async Task<Result> HandleAsync(string tenantSlug, string body, string? signature, CancellationToken cancellationToken)
    {
        // The signature comes first and does not depend on the institute, so a stranger learns nothing about which institutes exist.
        if (!WhatsAppSignatures.Verify(body ?? string.Empty, signature, _settings.WebhookSecret))
        {
            return Errors.WebhookSignatureInvalid;
        }

        var tenant = await _tenants.GetBySlugAsync((tenantSlug ?? string.Empty).Trim().ToLowerInvariant(), cancellationToken);
        if (tenant is null)
        {
            return Errors.InstituteNotFound;
        }

        WhatsAppWebhookPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<WhatsAppWebhookPayload>(body!, JsonOptions);
        }
        catch (JsonException)
        {
            return Errors.ValidationField("body", "The body is not the JSON we expect.");
        }

        var events = payload?.Events ?? [];
        if (events.Count > MaxEvents)
        {
            return Errors.ValidationField("events", $"Send at most {MaxEvents} events at a time.");
        }

        var applied = 0;
        foreach (var item in events)
        {
            if (item is null)
            {
                continue;
            }

            if (await ApplyAsync(tenant.Id, item, cancellationToken))
            {
                applied++;
            }
        }

        _logger.LogInformation("WhatsApp report for {Tenant}: {Applied} of {Total} events applied.", tenant.Slug, applied, events.Count);
        return Result.Success();
    }

    private async Task<bool> ApplyAsync(Guid tenantId, WhatsAppWebhookEvent item, CancellationToken cancellationToken)
    {
        switch ((item.Type ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "status":
            {
                if (string.IsNullOrWhiteSpace(item.ProviderMessageId) || !DeliveryReports.IsValid(item.Status?.Trim().ToLowerInvariant()))
                {
                    return false;
                }

                var code = await _messages.ApplyDeliveryReportAsync(
                    tenantId,
                    item.ProviderMessageId.Trim(),
                    item.Status!.Trim().ToLowerInvariant(),
                    item.At ?? _clock.UtcNow,
                    item.Error,
                    cancellationToken);
                return code == "ok";
            }

            case "reply":
            {
                if (string.IsNullOrWhiteSpace(item.From))
                {
                    return false;
                }

                var text = item.Text ?? string.Empty;
                var reply = await _messages.ApplyReplyAsync(
                    tenantId,
                    string.IsNullOrWhiteSpace(item.Id) ? null : item.Id.Trim(),
                    item.From,
                    text,
                    item.At ?? _clock.UtcNow,
                    StopWords.IsStop(text),
                    cancellationToken);

                if (reply.OptedOut)
                {
                    _logger.LogInformation("A family at {Phone} asked to stop WhatsApp messages.", PhoneNumbers.Mask(item.From));
                }

                return reply.Code == "ok";
            }

            default:
                return false;
        }
    }
}
