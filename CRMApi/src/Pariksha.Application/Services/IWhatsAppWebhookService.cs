using Pariksha.Application.Common;

namespace Pariksha.Application.Services;

/// <summary>What the WhatsApp provider tells us: delivery reports and the replies of families.</summary>
public interface IWhatsAppWebhookService
{
    /// <summary>
    /// Checks the signature of the raw body, then applies every event in it. The institute is named in the address, because the provider
    /// has one account for the platform. Reports that match nothing, and repeats, are accepted and ignored: telling the provider to retry
    /// would change nothing.
    /// </summary>
    Task<Result> HandleAsync(string tenantSlug, string body, string? signature, CancellationToken cancellationToken);
}
