using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>
/// The WhatsApp screen of the CRM: message templates, campaigns, and who a campaign can go to. The same routes as the React app's
/// crmWhatsapp.api.ts. Everything here needs the send-whatsapp permission (counsellors and the institute admin have it).
/// </summary>
[Route("api/v1/crm/whatsapp")]
[Authorize(Policy = Permissions.SendWhatsApp)]
public sealed class CrmWhatsAppController : ApiControllerBase
{
    private readonly IWhatsAppService _whatsApp;

    public CrmWhatsAppController(IWhatsAppService whatsApp)
    {
        _whatsApp = whatsApp;
    }

    /// <summary>The templates, the latest campaigns with their numbers, and the groups a campaign can go to.</summary>
    [HttpGet]
    public async Task<IActionResult> Overview(CancellationToken cancellationToken) =>
        Respond(await _whatsApp.GetOverviewAsync(cancellationToken));

    /// <summary>Saves a template and sends it to WhatsApp for approval. It shows as "in-review" until WhatsApp answers.</summary>
    [HttpPost("templates")]
    public async Task<IActionResult> CreateTemplate([FromBody] SaveTemplateRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _whatsApp.CreateTemplateAsync(request, cancellationToken), template => $"/api/v1/crm/whatsapp#{template.Id}");

    /// <summary>Changes a template and sends it for approval again. Not possible while WhatsApp is still looking at it.</summary>
    [HttpPut("templates/{id:guid}")]
    public async Task<IActionResult> UpdateTemplate(Guid id, [FromBody] SaveTemplateRequest request, CancellationToken cancellationToken) =>
        Respond(await _whatsApp.UpdateTemplateAsync(id, request, cancellationToken));

    /// <summary>Saves a campaign. With when = "now" it starts at once; "later" waits for scheduledAt; "draft" only saves it.</summary>
    [HttpPost("campaigns")]
    public async Task<IActionResult> CreateCampaign([FromBody] CreateCampaignRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _whatsApp.CreateCampaignAsync(request, cancellationToken), campaign => $"/api/v1/crm/whatsapp#{campaign.Id}");

    /// <summary>Sends a saved draft now.</summary>
    [HttpPost("campaigns/{id:guid}/send")]
    public async Task<IActionResult> SendCampaign(Guid id, CancellationToken cancellationToken) =>
        Respond(await _whatsApp.LaunchCampaignAsync(id, cancellationToken));

    /// <summary>
    /// Drops a draft or scheduled campaign. A campaign that is already going out keeps what was sent and stops the rest. One that has
    /// finished cannot be cancelled.
    /// </summary>
    [HttpPost("campaigns/{id:guid}/cancel")]
    public async Task<IActionResult> CancelCampaign(Guid id, CancellationToken cancellationToken) =>
        RespondNoContent(await _whatsApp.CancelCampaignAsync(id, cancellationToken));
}
