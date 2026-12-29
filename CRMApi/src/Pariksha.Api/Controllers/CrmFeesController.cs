using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>Fee plans and the money the front desk writes down. The same routes as the React app's crmFees.api.ts.</summary>
[Route("api/v1/crm/fees")]
public sealed class CrmFeesController : ApiControllerBase
{
    private readonly IFeeService _fees;
    private readonly IMessageSender _messages;

    public CrmFeesController(IFeeService fees, IMessageSender messages)
    {
        _fees = fees;
        _messages = messages;
    }

    /// <summary>A page of students on a plan with their balances, the numbers for everyone on a plan, and the batches to filter by.</summary>
    [HttpGet]
    [Authorize(Policy = Permissions.SeeRevenue)]
    public async Task<IActionResult> List([FromQuery] FeeQuery query, CancellationToken cancellationToken) =>
        Respond(await _fees.ListAsync(query, cancellationToken));

    /// <summary>Every student that matches the filters, as CSV. Not only the page on screen.</summary>
    [HttpGet("export")]
    [Authorize(Policy = Permissions.SeeRevenue)]
    public async Task<IActionResult> Export([FromQuery] FeeQuery query, CancellationToken cancellationToken) =>
        RespondCsv(await _fees.ExportAsync(query, cancellationToken), "fees.csv");

    /// <summary>The instalments and receipts of one student.</summary>
    [HttpGet("{studentId:guid}")]
    [Authorize(Policy = Permissions.SeeRevenue)]
    public async Task<IActionResult> Get(Guid studentId, CancellationToken cancellationToken) =>
        Respond(await _fees.GetPlanAsync(studentId, cancellationToken));

    /// <summary>Writes down money received at the desk. It goes to the oldest open instalment first, and a receipt is issued.</summary>
    [HttpPost("{studentId:guid}/payments")]
    [Authorize(Policy = Permissions.CollectFees)]
    public async Task<IActionResult> RecordPayment(Guid studentId, [FromBody] RecordPaymentRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _fees.RecordPaymentAsync(studentId, request, cancellationToken), plan => $"/api/v1/crm/fees/{plan.StudentId}");

    /// <summary>
    /// Sends the fee reminder on WhatsApp to a student who owes money. The text is filled in from the plan (name, amount of the next
    /// instalment, its due date). Nothing is sent to a student who switched WhatsApp reminders off or owes nothing.
    /// </summary>
    [HttpPost("{studentId:guid}/reminder")]
    [Authorize(Policy = Permissions.CollectFees)]
    public async Task<IActionResult> SendReminder(Guid studentId, CancellationToken cancellationToken) =>
        Respond(await _messages.SendFeeReminderAsync(studentId, cancellationToken));
}
