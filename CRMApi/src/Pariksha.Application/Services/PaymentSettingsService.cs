using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;

namespace Pariksha.Application.Services;

public sealed class PaymentSettingsService : IPaymentSettingsService
{
    private const string LivePrefix = "rzp_live_";

    private readonly IPaymentRepository _payments;
    private readonly ITenantRepository _tenants;
    private readonly IRazorpayGateway _gateway;
    private readonly ISecretProtector _secrets;
    private readonly IWebhookUrls _webhookUrls;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<UpdatePaymentSettingsRequest> _validator;

    public PaymentSettingsService(
        IPaymentRepository payments,
        ITenantRepository tenants,
        IRazorpayGateway gateway,
        ISecretProtector secrets,
        IWebhookUrls webhookUrls,
        ICurrentUser currentUser,
        IValidator<UpdatePaymentSettingsRequest> validator)
    {
        _payments = payments;
        _tenants = tenants;
        _gateway = gateway;
        _secrets = secrets;
        _webhookUrls = webhookUrls;
        _currentUser = currentUser;
        _validator = validator;
    }

    public async Task<Result<PaymentSettingsDto>> GetAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        return await ReadAsync(tenantId, cancellationToken);
    }

    public async Task<Result<PaymentSettingsDto>> UpdateAsync(UpdatePaymentSettingsRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new UpdatePaymentSettingsRequest()) with
        {
            KeyId = (request?.KeyId ?? string.Empty).Trim(),
            KeySecret = NullIfBlank(request?.KeySecret),
            WebhookSecret = NullIfBlank(request?.WebhookSecret),
        };

        if (await _validator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var existing = await _payments.GetSettingsAsync(tenantId, cancellationToken);
        var stored = existing is not null && existing.RazorpayKeySecretEnc.Length > 0 && existing.RazorpayWebhookSecretEnc.Length > 0;
        var keyChanged = existing is null || !string.Equals(existing.RazorpayKeyId, request.KeyId, StringComparison.Ordinal);

        // A key id belongs to one secret: a new id needs the secret that goes with it. Nothing saved yet needs both secrets.
        if (request.KeySecret is null && (keyChanged || !stored))
        {
            return Errors.ValidationField("keySecret", "Paste the key secret that goes with this key id.");
        }

        if (request.WebhookSecret is null && !stored)
        {
            return Errors.ValidationField("webhookSecret", "Choose a webhook secret. The same text goes into Razorpay's webhook settings.");
        }

        // Razorpay is asked whenever the key or its secret is new, so a typo is found now and not when the first student pays.
        if (request.KeySecret is not null)
        {
            var checkedKeys = await _gateway.CheckCredentialsAsync(new RazorpayCredentials(request.KeyId, request.KeySecret), cancellationToken);
            if (checkedKeys.IsFailure)
            {
                return checkedKeys.Error;
            }
        }

        // The table holds one key version for both secrets. When only one is replaced, the other is encrypted again with the current key.
        var version = _secrets.CurrentVersion;
        var rewriteOthers = existing is not null && existing.KeyVersion != version;
        var keyEnc = request.KeySecret is not null
            ? _secrets.Protect(request.KeySecret)
            : rewriteOthers ? _secrets.Protect(_secrets.Unprotect(existing!.RazorpayKeySecretEnc, existing.KeyVersion)) : null;
        var webhookEnc = request.WebhookSecret is not null
            ? _secrets.Protect(request.WebhookSecret)
            : rewriteOthers ? _secrets.Protect(_secrets.Unprotect(existing!.RazorpayWebhookSecretEnc, existing.KeyVersion)) : null;

        var saved = await _payments.SaveSettingsAsync(
            tenantId,
            userId,
            request.KeyId,
            keyEnc,
            webhookEnc,
            version,
            request.KeyId.StartsWith(LivePrefix, StringComparison.Ordinal),
            request.Enabled,
            cancellationToken);

        if (!saved)
        {
            return Errors.ValidationField("keySecret", "Paste the key secret and the webhook secret.");
        }

        return await ReadAsync(tenantId, cancellationToken);
    }

    private async Task<Result<PaymentSettingsDto>> ReadAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var tenant = await _tenants.GetAsync(tenantId, cancellationToken);
        if (tenant is null)
        {
            return Errors.InstituteNotFound;
        }

        var settings = await _payments.GetSettingsAsync(tenantId, cancellationToken);
        var webhookUrl = _webhookUrls.RazorpayWebhook(tenant.Slug);
        if (settings is null)
        {
            return new PaymentSettingsDto { WebhookUrl = webhookUrl };
        }

        var keySet = settings.RazorpayKeySecretEnc.Length > 0;
        var webhookSet = settings.RazorpayWebhookSecretEnc.Length > 0;
        return new PaymentSettingsDto
        {
            KeyId = settings.RazorpayKeyId,
            KeySecretSet = keySet,
            WebhookSecretSet = webhookSet,
            IsLive = settings.IsLive,
            Enabled = settings.Enabled,
            WebhookUrl = webhookUrl,
            Configured = settings.RazorpayKeyId.Length > 0 && keySet && webhookSet,
            UpdatedAt = settings.UpdatedAt,
        };
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
