using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Services;
using Pariksha.Domain.Messaging;

namespace Pariksha.Api.Controllers;

/// <summary>
/// The WhatsApp provider tells us here whether a message was delivered or read, and what families wrote back (including "STOP"). The
/// request has no sign-in and no X-Tenant header: the institute is in the address, and the signature, made over the exact bytes of
/// the body with the platform's WhatsApp__WebhookSecret, is the proof that the provider sent it.
/// </summary>
[Route("api/v1/webhooks/whatsapp")]
[AllowAnonymous]
public sealed class WhatsAppWebhookController : ApiControllerBase
{
    /// <summary>A batch of 500 events is well under a megabyte.</summary>
    private const int MaxBodyBytes = 1024 * 1024;

    private readonly IWhatsAppWebhookService _webhook;

    public WhatsAppWebhookController(IWhatsAppWebhookService webhook)
    {
        _webhook = webhook;
    }

    /// <summary>
    /// 204 when the events are handled, were handled before, or match nothing of ours. 401 when the signature is missing or wrong (the
    /// X-Pariksha-Signature header holds the hex HMAC-SHA256 of the body). 422 when the body is not valid. Give the provider (or the
    /// relay in front of it) this address with the institute's slug at the end.
    /// </summary>
    [HttpPost("{slug}")]
    [Consumes("application/json")]
    [RequestSizeLimit(MaxBodyBytes)]
    [EnableRateLimiting(RateLimitPolicies.Webhook)]
    public async Task<IActionResult> Receive(string slug, CancellationToken cancellationToken)
    {
        // The signature covers the exact bytes that were sent, so the body is read as text and not bound to a model.
        string body;
        using (var reader = new StreamReader(Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true))
        {
            body = await reader.ReadToEndAsync(cancellationToken);
        }

        var signature = Request.Headers[WhatsAppSignatures.HeaderName].FirstOrDefault();
        return RespondNoContent(await _webhook.HandleAsync(slug, body, signature, cancellationToken));
    }
}
