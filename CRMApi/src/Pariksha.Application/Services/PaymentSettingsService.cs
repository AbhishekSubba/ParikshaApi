using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

public sealed class PaymentSettingsService : IPaymentSettingsService
{
    private const string LivePrefix = "rzp_live_";

    private readonly IRazorpaySettings _razorpay;
    private readonly ITenantRepository _tenants;
    private readonly IWebhookUrls _webhookUrls;
    private readonly ICurrentUser _currentUser;

    public PaymentSettingsService(IRazorpaySettings razorpay, ITenantRepository tenants, IWebhookUrls webhookUrls, ICurrentUser currentUser)
    {
        _razorpay = razorpay;
        _tenants = tenants;
        _webhookUrls = webhookUrls;
        _currentUser = currentUser;
    }

    public async Task<Result<PaymentSettingsDto>> GetAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var tenant = await _tenants.GetAsync(tenantId, cancellationToken);
        if (tenant is null)
        {
            return Errors.InstituteNotFound;
        }

        var keysSet = _razorpay.Credentials is not null;
        var webhookSet = _razorpay.WebhookSecret.Length > 0;
        return new PaymentSettingsDto
        {
            KeyId = _razorpay.KeyId,
            KeysSet = keysSet,
            WebhookSecretSet = webhookSet,
            IsLive = _razorpay.KeyId.StartsWith(LivePrefix, StringComparison.Ordinal),
            Enabled = _razorpay.Enabled,
            WebhookUrl = _webhookUrls.RazorpayWebhook(tenant.Slug),
            Configured = keysSet && webhookSet,
        };
    }
}
