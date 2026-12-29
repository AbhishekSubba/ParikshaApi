using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>Leads, from the first enquiry to admission. The same routes as the React app's crmLeads.api.ts and crmFollowUps.api.ts.</summary>
[Route("api/v1/crm")]
public sealed class CrmLeadsController : ApiControllerBase
{
    private readonly ILeadService _leads;
    private readonly IFollowUpService _followUps;
    private readonly IMessageSender _messages;

    public CrmLeadsController(ILeadService leads, IFollowUpService followUps, IMessageSender messages)
    {
        _leads = leads;
        _followUps = followUps;
        _messages = messages;
    }

    /// <summary>Every lead that matches the filters, with the counts for the board. Phone numbers are masked.</summary>
    [HttpGet("leads")]
    [Authorize(Policy = Permissions.ViewLeads)]
    public async Task<IActionResult> List([FromQuery] LeadQuery query, CancellationToken cancellationToken) =>
        Respond(await _leads.ListAsync(query, cancellationToken));

    /// <summary>One lead with its quote and its next follow-up.</summary>
    [HttpGet("leads/{id:guid}")]
    [Authorize(Policy = Permissions.ViewLeads)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await _leads.GetAsync(id, cancellationToken));

    /// <summary>The full phone number. Every look is written down with the person who asked.</summary>
    [HttpPost("leads/{id:guid}/reveal-phone")]
    [Authorize(Policy = Permissions.ViewLeads)]
    public async Task<IActionResult> RevealPhone(Guid id, CancellationToken cancellationToken) =>
        Respond(await _leads.RevealPhoneAsync(id, cancellationToken));

    /// <summary>The timeline of the lead, newest first.</summary>
    [HttpGet("leads/{id:guid}/events")]
    [Authorize(Policy = Permissions.ViewLeads)]
    public async Task<IActionResult> Events(Guid id, CancellationToken cancellationToken) =>
        Respond(await _leads.ListEventsAsync(id, cancellationToken));

    /// <summary>Adds a lead. A follow-up is booked in the same step when a time is given.</summary>
    [HttpPost("leads")]
    [Authorize(Policy = Permissions.EditLeads)]
    public async Task<IActionResult> Create([FromBody] CreateLeadRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _leads.CreateAsync(request, cancellationToken), lead => $"/api/v1/crm/leads/{lead.Id}");

    /// <summary>Moves a lead to another stage. "admitted" makes the lead a student with a fee plan and cannot be undone.</summary>
    [HttpPut("leads/{id:guid}/stage")]
    [Authorize(Policy = Permissions.EditLeads)]
    public async Task<IActionResult> Move(Guid id, [FromBody] MoveLeadRequest request, CancellationToken cancellationToken) =>
        Respond(await _leads.MoveAsync(id, request, cancellationToken));

    /// <summary>Changes the course fee, the scholarship and how the family will pay.</summary>
    [HttpPut("leads/{id:guid}/quote")]
    [Authorize(Policy = Permissions.EditLeads)]
    public async Task<IActionResult> UpdateQuote(Guid id, [FromBody] UpdateQuoteRequest request, CancellationToken cancellationToken) =>
        Respond(await _leads.UpdateQuoteAsync(id, request, cancellationToken));

    /// <summary>Writes a note or a call on the timeline.</summary>
    [HttpPost("leads/{id:guid}/events")]
    [Authorize(Policy = Permissions.EditLeads)]
    public async Task<IActionResult> AddEvent(Guid id, [FromBody] AddLeadEventRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _leads.AddEventAsync(id, request, cancellationToken), item => $"/api/v1/crm/leads/{id}/events#{item.Id}");

    /// <summary>
    /// Sends an approved WhatsApp template to the lead's phone and writes it on the timeline. Needs both permissions: the person
    /// edits the lead (the line goes on its timeline) and may send WhatsApp. A lead who did not agree to WhatsApp gets nothing.
    /// </summary>
    [HttpPost("leads/{id:guid}/whatsapp")]
    [Authorize(Policy = Permissions.EditLeads)]
    [Authorize(Policy = Permissions.SendWhatsApp)]
    public async Task<IActionResult> SendWhatsApp(Guid id, [FromBody] SendLeadWhatsAppRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _messages.SendToLeadAsync(id, request, cancellationToken), item => $"/api/v1/crm/leads/{id}/events#{item.Id}");

    /// <summary>The staff who can look after leads.</summary>
    [HttpGet("counsellors")]
    [Authorize(Policy = Permissions.ViewLeads)]
    public async Task<IActionResult> Counsellors(CancellationToken cancellationToken) =>
        Respond(await _leads.ListCounsellorsAsync(cancellationToken));

    // ------------------------------------------------------------------ Follow-ups

    /// <summary>One week of follow-ups, and the open ones that are late or due today.</summary>
    [HttpGet("follow-ups")]
    [Authorize(Policy = Permissions.ViewLeads)]
    public async Task<IActionResult> FollowUps([FromQuery] FollowUpQuery query, CancellationToken cancellationToken) =>
        Respond(await _followUps.GetBoardAsync(query, cancellationToken));

    /// <summary>Books a call, chat, visit or demo class for a lead.</summary>
    [HttpPost("leads/{leadId:guid}/follow-ups")]
    [Authorize(Policy = Permissions.EditLeads)]
    public async Task<IActionResult> ScheduleFollowUp(Guid leadId, [FromBody] ScheduleFollowUpRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _followUps.ScheduleAsync(leadId, request, cancellationToken), item => $"/api/v1/crm/follow-ups/{item.Id}");

    /// <summary>Marks a follow-up as done. Doing it twice is fine.</summary>
    [HttpPost("follow-ups/{id:guid}/done")]
    [Authorize(Policy = Permissions.EditLeads)]
    public async Task<IActionResult> CompleteFollowUp(Guid id, CancellationToken cancellationToken) =>
        Respond(await _followUps.CompleteAsync(id, cancellationToken));
}
