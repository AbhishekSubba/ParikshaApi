using System.Text.Json;
using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Messaging;

namespace Pariksha.Application.Services;

public sealed class MessagingWorker : IMessagingWorker
{
    /// <summary>How many due campaigns or waiting templates one run looks at.</summary>
    private const int SweepLimit = 50;

    private readonly IMessagingRepository _messages;
    private readonly IWhatsAppProvider _provider;
    private readonly IClock _clock;
    private readonly MessagingSettings _settings;
    private readonly ILogger<MessagingWorker> _logger;

    public MessagingWorker(
        IMessagingRepository messages,
        IWhatsAppProvider provider,
        IClock clock,
        MessagingSettings settings,
        ILogger<MessagingWorker> logger)
    {
        _messages = messages;
        _provider = provider;
        _clock = clock;
        _settings = settings;
        _logger = logger;
    }

    public async Task<bool> StartCampaignAsync(Guid tenantId, Guid campaignId, CancellationToken cancellationToken)
    {
        var today = IndiaTime.Today(_clock.UtcNow);
        var started = await _messages.StartCampaignAsync(tenantId, campaignId, today, cancellationToken);

        switch (started.Code)
        {
            case "ok":
                _logger.LogInformation(
                    "Campaign {CampaignId} started: {Queued} messages queued, {Skipped} people left out.",
                    campaignId,
                    started.Queued,
                    started.Skipped);
                return true;
            case "TEMPLATE_IN_REVIEW":
                _logger.LogInformation("Campaign {CampaignId} waits: its template was changed and WhatsApp has not answered yet.", campaignId);
                return false;
            case "TEMPLATE_UNAVAILABLE":
                _logger.LogWarning("Campaign {CampaignId} was dropped: WhatsApp did not approve the changed template.", campaignId);
                return false;
            default:
                // NOT_DUE: another worker started it first, or it was cancelled. Nothing to do.
                return false;
        }
    }

    public async Task<int> StartDueCampaignsAsync(CancellationToken cancellationToken)
    {
        var due = await _messages.ListDueCampaignsAsync(SweepLimit, cancellationToken);

        var started = 0;
        foreach (var campaign in due)
        {
            try
            {
                if (await StartCampaignAsync(campaign.TenantId, campaign.Id, cancellationToken))
                {
                    started++;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One broken campaign must not hold up the others. It is still due, so the next run tries it again.
                _logger.LogError(exception, "Campaign {CampaignId} could not be started.", campaign.Id);
            }
        }

        return started;
    }

    public async Task<int> DispatchAsync(CancellationToken cancellationToken)
    {
        var worker = $"{Environment.MachineName}-{Environment.ProcessId}";
        var batchSize = Math.Clamp(_settings.BatchSize, 1, 500);
        var limit = Math.Max(_settings.MaxMessagesPerRun, batchSize);
        var concurrency = Math.Clamp(_settings.Concurrency, 1, 32);

        var handled = 0;
        while (handled < limit)
        {
            var batch = await _messages.ClaimMessagesAsync(Math.Min(batchSize, limit - handled), worker, cancellationToken);
            if (batch.Count == 0)
            {
                break;
            }

            await Parallel.ForEachAsync(
                batch,
                new ParallelOptions { MaxDegreeOfParallelism = concurrency, CancellationToken = cancellationToken },
                async (message, token) => await SendOneAsync(message, token));

            handled += batch.Count;
        }

        if (handled > 0)
        {
            _logger.LogInformation("Messaging run done: {Count} messages handled.", handled);
        }

        return handled;
    }

    public async Task<int> SyncTemplateReviewsAsync(CancellationToken cancellationToken)
    {
        var pending = await _messages.ListPendingTemplatesAsync(SweepLimit, cancellationToken);

        var answered = 0;
        foreach (var template in pending)
        {
            try
            {
                if (await SyncOneTemplateAsync(template, cancellationToken))
                {
                    answered++;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogError(exception, "Template {TemplateId} could not be checked with WhatsApp.", template.Id);
            }
        }

        return answered;
    }

    public async Task<int> UnlockStaleAsync(CancellationToken cancellationToken)
    {
        var changed = await _messages.UnlockStaleMessagesAsync(_settings.StaleMinutes, _settings.MaxAttempts, cancellationToken);
        if (changed > 0)
        {
            _logger.LogWarning("{Count} messages were left half sent by a worker that stopped.", changed);
        }

        return changed;
    }

    private async Task<bool> SyncOneTemplateAsync(PendingTemplateRecord template, CancellationToken cancellationToken)
    {
        var providerId = template.ProviderTemplateId;
        if (providerId is null)
        {
            var submitted = await _provider.SubmitTemplateAsync(
                template.Name, template.Body, TemplateRules.ExtractVariables(template.Body), cancellationToken);
            if (submitted.IsFailure)
            {
                _logger.LogWarning("WhatsApp did not take template {TemplateId}: {Error}. It is tried again at the next run.", template.Id, submitted.Error.Message);
                return false;
            }

            providerId = submitted.Value;
            if (!await _messages.SetTemplateProviderIdAsync(template.TenantId, template.Id, template.Body, providerId, cancellationToken))
            {
                // It was changed while it was on its way. The next run sends the new text.
                return false;
            }
        }

        var review = await _provider.GetTemplateReviewAsync(providerId, cancellationToken);
        if (review.IsFailure)
        {
            _logger.LogWarning("Could not ask WhatsApp about template {TemplateId}: {Error}.", template.Id, review.Error.Message);
            return false;
        }

        var status = review.Value.Status switch
        {
            WhatsAppReviewStatus.Approved => TemplateStatuses.Approved,
            WhatsAppReviewStatus.Rejected => TemplateStatuses.Rejected,
            _ => null,
        };

        if (status is null)
        {
            return false;
        }

        var applied = await _messages.ReviewTemplateAsync(template.TenantId, template.Id, providerId, status, review.Value.Reason, cancellationToken);
        if (applied)
        {
            _logger.LogInformation("Template {TemplateId} was {Status} by WhatsApp.", template.Id, status);
        }

        return applied;
    }

    /// <summary>Sends one message and writes down what happened. It never throws for a failed send: that is an outcome, not a crash.</summary>
    private async Task SendOneAsync(ClaimedMessageRecord message, CancellationToken cancellationToken)
    {
        WhatsAppSendResult result;
        try
        {
            result = await _provider.SendAsync(
                new OutgoingWhatsAppMessage(
                    message.Id,
                    message.TenantId,
                    message.ToPhone,
                    message.Body,
                    message.TemplateName,
                    message.ProviderTemplateId,
                    ReadVariables(message.Variables)),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Sending message {MessageId} to {Phone} failed unexpectedly.", message.Id, PhoneNumbers.Mask(message.ToPhone));
            result = WhatsAppSendResult.Temporary("The provider failed unexpectedly.");
        }

        switch (result.Status)
        {
            case WhatsAppSendStatus.Sent:
                await _messages.FinishMessageAsync(message.Id, MessageOutcomes.Sent, result.ProviderMessageId, null, null, cancellationToken);
                break;
            case WhatsAppSendStatus.Delivered:
                await _messages.FinishMessageAsync(message.Id, MessageOutcomes.Delivered, result.ProviderMessageId, null, null, cancellationToken);
                break;
            case WhatsAppSendStatus.TemporaryFailure when RetryPolicy.ShouldRetry(message.Attempts, _settings.MaxAttempts):
                await _messages.FinishMessageAsync(
                    message.Id,
                    MessageOutcomes.Retry,
                    null,
                    result.Error,
                    RetryPolicy.NextAttemptAt(message.Attempts, _clock.UtcNow),
                    cancellationToken);
                break;
            default:
                _logger.LogWarning(
                    "Message {MessageId} to {Phone} was given up after {Attempts} tries: {Error}",
                    message.Id,
                    PhoneNumbers.Mask(message.ToPhone),
                    message.Attempts,
                    result.Error);
                await _messages.FinishMessageAsync(message.Id, MessageOutcomes.Failed, null, result.Error, null, cancellationToken);
                break;
        }
    }

    private static IReadOnlyDictionary<string, string> ReadVariables(string json)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            using var document = JsonDocument.Parse(json);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() is { } text)
                {
                    values[property.Name] = text;
                }
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // The text is already filled in; a damaged copy of the values only matters to a provider that sends them separately.
        }

        return values;
    }
}
