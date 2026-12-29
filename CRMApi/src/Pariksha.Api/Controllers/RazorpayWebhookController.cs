using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Services;

namespace Pariksha.Api.Controllers;

/// <summary>
/// Razorpay tells us about payments here. The request has no sign-in and no X-Tenant header: the institute is in the address, and
/// the signature, made with that institute's webhook secret, is the proof that Razorpay sent it. This is what gives a student their
/// series when they paid and then closed the browser.
/// </summary>
[Route("api/v1/webhooks/razorpay")]
[AllowAnonymous]
public sealed class RazorpayWebhookController : ApiControllerBase
{
    /// <summary>Razorpay's events are a few kilobytes.</summary>
    private const int MaxBodyBytes = 256 * 1024;

    private readonly IPaymentService _payments;

    public RazorpayWebhookController(IPaymentService payments)
    {
        _payments = payments;
    }

    /// <summary>
    /// 200 when the event is handled or was handled before. 401 when the signature is wrong. 5xx makes Razorpay try again later.
    /// Paste the address of this endpoint, with the institute's slug at the end, into Razorpay under Webhooks, and turn on the events
    /// payment.captured, order.paid and payment.failed.
    /// </summary>
    [HttpPost("{slug}")]
    [Consumes("application/json")]
    [RequestSizeLimit(MaxBodyBytes)]
    [EnableRateLimiting(RateLimitPolicies.Webhook)]
    public async Task<IActionResult> Receive(string slug, CancellationToken cancellationToken)
    {
        // The signature is made over the exact bytes Razorpay sent, so the body is read as text, not bound to a model.
        string body;
        using (var reader = new StreamReader(Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true))
        {
            body = await reader.ReadToEndAsync(cancellationToken);
        }

        var signature = Request.Headers["X-Razorpay-Signature"].FirstOrDefault();
        var eventId = Request.Headers["X-Razorpay-Event-Id"].FirstOrDefault();

        return RespondNoContent(await _payments.HandleWebhookAsync(slug, body, signature, eventId, cancellationToken));
    }
}
