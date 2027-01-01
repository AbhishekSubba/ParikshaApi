using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>Shows an Admin whether online payments are set up. The keys themselves are in the server's configuration.</summary>
public interface IPaymentSettingsService
{
    Task<Result<PaymentSettingsDto>> GetAsync(CancellationToken cancellationToken);
}
