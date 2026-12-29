using Microsoft.Extensions.Options;
using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Payments;

public sealed class WebhookUrls : IWebhookUrls
{
    private readonly IOptions<PaymentsOptions> _options;

    public WebhookUrls(IOptions<PaymentsOptions> options)
    {
        _options = options;
    }

    public string RazorpayWebhook(string tenantSlug)
    {
        var path = $"/api/v1/webhooks/razorpay/{Uri.EscapeDataString(tenantSlug)}";
        var baseUrl = _options.Value.PublicApiUrl.Trim().TrimEnd('/');

        // Without a public address the admin still sees the path, and knows to put the address of the API in front of it.
        return baseUrl.Length == 0 ? path : baseUrl + path;
    }
}
