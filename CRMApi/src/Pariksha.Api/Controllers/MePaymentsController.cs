using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Pariksha.Api.RateLimiting;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>What a student does about money: pay online, and look at what they paid.</summary>
[Route("api/v1/me")]
[Authorize(Roles = Roles.Student)]
public sealed class MePaymentsController : ApiControllerBase
{
    private readonly IPaymentService _payments;

    public MePaymentsController(IPaymentService payments)
    {
        _payments = payments;
    }

    /// <summary>
    /// Opens a Razorpay order for a test series, a yearly exam plan or the course fee. The answer has what Razorpay's checkout window needs; the
    /// student's browser opens it with those values. The money goes to the institute's own Razorpay account.
    /// </summary>
    [HttpPost("checkout")]
    [EnableRateLimiting(RateLimitPolicies.Checkout)]
    public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request, CancellationToken cancellationToken) =>
        Respond(await _payments.CheckoutAsync(request, cancellationToken));

    /// <summary>The checkout window says the payment went through. The signature is checked before the student gets anything.</summary>
    [HttpPost("checkout/verify")]
    [EnableRateLimiting(RateLimitPolicies.Checkout)]
    public async Task<IActionResult> Verify([FromBody] VerifyPaymentRequest request, CancellationToken cancellationToken) =>
        Respond(await _payments.VerifyAsync(request, cancellationToken));

    /// <summary>The window was closed or the payment failed. A later success for the same order still counts.</summary>
    [HttpPost("checkout/failed")]
    [EnableRateLimiting(RateLimitPolicies.Checkout)]
    public async Task<IActionResult> Failed([FromBody] PaymentFailedRequest request, CancellationToken cancellationToken) =>
        RespondNoContent(await _payments.ReportFailureAsync(request, cancellationToken));

    /// <summary>The student's payments, newest first.</summary>
    [HttpGet("payments")]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Respond(await _payments.ListMineAsync(cancellationToken));

    /// <summary>One of the student's own receipts.</summary>
    [HttpGet("receipts/{id:guid}")]
    public async Task<IActionResult> Receipt(Guid id, CancellationToken cancellationToken) =>
        Respond(await _payments.GetMyReceiptAsync(id, cancellationToken));
}
