using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>The institute's own Razorpay keys. Money goes straight to the institute's account.</summary>
public interface IPaymentSettingsService
{
    Task<Result<PaymentSettingsDto>> GetAsync(CancellationToken cancellationToken);

    /// <summary>Saves the keys. They are checked with Razorpay first, and the secrets are stored encrypted. Never read back.</summary>
    Task<Result<PaymentSettingsDto>> UpdateAsync(UpdatePaymentSettingsRequest request, CancellationToken cancellationToken);
}
