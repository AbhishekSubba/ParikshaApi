using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>One WhatsApp message to one person, sent while the person at the desk waits.</summary>
public interface IMessageSender
{
    /// <summary>Sends an approved template to a lead who agreed, and writes it on the lead's timeline. Returns that timeline line.</summary>
    Task<Result<LeadEventDto>> SendToLeadAsync(Guid leadId, SendLeadWhatsAppRequest request, CancellationToken cancellationToken);

    /// <summary>Sends the fee reminder to a student who owes something and has not switched WhatsApp reminders off.</summary>
    Task<Result<ReminderResultDto>> SendFeeReminderAsync(Guid studentId, CancellationToken cancellationToken);
}
