using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>Leads: from the first enquiry to admission.</summary>
public interface ILeadService
{
    /// <summary>Every lead that matches the filters, with the counts for the header and the board. Phone numbers are hidden.</summary>
    Task<Result<LeadListDto>> ListAsync(LeadQuery query, CancellationToken cancellationToken);

    Task<Result<LeadDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The full phone number. Who asked and when is written down, because a phone number is personal data.</summary>
    Task<Result<RevealPhoneDto>> RevealPhoneAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<LeadEventDto>>> ListEventsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Adds a lead. A call is booked in the same step when a time is given.</summary>
    Task<Result<LeadDetailDto>> CreateAsync(CreateLeadRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Moves a lead to another stage. A lead is lost with a reason. "Admitted" turns the lead into a student with a fee plan: it
    /// needs the Gmail on the lead, and it cannot be undone.
    /// </summary>
    Task<Result<LeadSummaryDto>> MoveAsync(Guid id, MoveLeadRequest request, CancellationToken cancellationToken);

    /// <summary>Changes the course fee, the scholarship and how the family will pay.</summary>
    Task<Result<LeadDetailDto>> UpdateQuoteAsync(Guid id, UpdateQuoteRequest request, CancellationToken cancellationToken);

    /// <summary>Writes a note or a call log on the timeline.</summary>
    Task<Result<LeadEventDto>> AddEventAsync(Guid id, AddLeadEventRequest request, CancellationToken cancellationToken);

    /// <summary>The staff who can look after leads.</summary>
    Task<Result<IReadOnlyList<CounsellorDto>>> ListCounsellorsAsync(CancellationToken cancellationToken);
}
