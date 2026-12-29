using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Jobs;

/// <summary>
/// Every hour, closes the online payments that nobody paid within a day (the student closed the window and never came back). They
/// show as failed in the student's history. A payment that arrives late still counts: Razorpay's webhook marks it paid.
/// </summary>
public sealed class PaymentsAbandonJob
{
    private readonly IPaymentRepository _payments;
    private readonly ILogger<PaymentsAbandonJob> _logger;

    public PaymentsAbandonJob(IPaymentRepository payments, ILogger<PaymentsAbandonJob> logger)
    {
        _payments = payments;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var count = await _payments.AbandonStaleAsync(cancellationToken);
        _logger.LogDebug("Payments sweep done: {Count} abandoned.", count);
    }
}
