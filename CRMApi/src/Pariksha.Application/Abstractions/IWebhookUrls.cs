namespace Pariksha.Application.Abstractions;

/// <summary>The public address of this API, as Razorpay sees it, for the webhook an institute pastes into Razorpay's dashboard.</summary>
public interface IWebhookUrls
{
    string RazorpayWebhook(string tenantSlug);
}
