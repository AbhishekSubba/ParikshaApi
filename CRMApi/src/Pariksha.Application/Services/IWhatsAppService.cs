using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>Templates and campaigns: the WhatsApp screen of the CRM.</summary>
public interface IWhatsAppService
{
    /// <summary>Templates, the latest campaigns with their numbers, and the groups a campaign can go to.</summary>
    Task<Result<WhatsAppOverviewDto>> GetOverviewAsync(CancellationToken cancellationToken);

    /// <summary>Saves a template and sends it to WhatsApp for approval. It cannot be used until WhatsApp approves it.</summary>
    Task<Result<WhatsAppTemplateDto>> CreateTemplateAsync(SaveTemplateRequest request, CancellationToken cancellationToken);

    /// <summary>Changes a template and sends it for approval again. Not while WhatsApp is still looking at it.</summary>
    Task<Result<WhatsAppTemplateDto>> UpdateTemplateAsync(Guid id, SaveTemplateRequest request, CancellationToken cancellationToken);

    /// <summary>Saves a campaign and, when it is to go out now, asks for it to start. Only people who agreed to WhatsApp get it.</summary>
    Task<Result<CampaignDto>> CreateCampaignAsync(CreateCampaignRequest request, CancellationToken cancellationToken);

    /// <summary>Sends a saved draft now.</summary>
    Task<Result<CampaignDto>> LaunchCampaignAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Drops a draft or scheduled campaign. One that is already going out keeps what was sent and stops the rest.</summary>
    Task<Result> CancelCampaignAsync(Guid id, CancellationToken cancellationToken);
}
