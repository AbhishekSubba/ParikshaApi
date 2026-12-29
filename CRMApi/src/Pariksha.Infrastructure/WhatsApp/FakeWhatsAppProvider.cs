using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Crm;

namespace Pariksha.Infrastructure.WhatsApp;

/// <summary>
/// The provider that ships with the API. It sends nothing: it writes each message to the log (with the phone number masked) and says
/// it was sent. It is for development, demos and tests, and it lets every screen and the whole queue be tried without a WhatsApp account.
/// It logs the text of each message, which holds names and fee amounts, so it is not for production.
/// <para>
/// To try the failure paths, a number ending in 0000 is refused for good ("not a WhatsApp number") and one ending in 9999 fails for now
/// ("busy"), so the retry rules can be seen at work. A template that contains the word "guaranteed" is rejected, like WhatsApp rejects
/// promises of results; any other template is approved after <see cref="FakeWhatsAppOptions.ApprovalSeconds"/>.
/// </para>
/// </summary>
public sealed class FakeWhatsAppProvider : IWhatsAppProvider
{
    // The id of a template carries what the provider needs to decide later, so it can answer even after the API restarted:
    // fake-<unix seconds it was sent>-<a for approve, r for reject>-<random>.
    private const string IdPrefix = "fake-";

    private readonly IClock _clock;
    private readonly IOptions<WhatsAppOptions> _options;
    private readonly ILogger<FakeWhatsAppProvider> _logger;

    public FakeWhatsAppProvider(IClock clock, IOptions<WhatsAppOptions> options, ILogger<FakeWhatsAppProvider> logger)
    {
        _clock = clock;
        _options = options;
        _logger = logger;
    }

    public Task<Result<string>> SubmitTemplateAsync(string name, string body, IReadOnlyList<string> variables, CancellationToken cancellationToken)
    {
        var verdict = body.Contains("guaranteed", StringComparison.OrdinalIgnoreCase) ? 'r' : 'a';
        var id = $"{IdPrefix}{_clock.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)}-{verdict}-{Guid.NewGuid():N}";

        _logger.LogInformation("WhatsApp (fake) took template {Name} for review as {Id}.", name, id);
        return Task.FromResult<Result<string>>(id);
    }

    public Task<Result<WhatsAppTemplateReview>> GetTemplateReviewAsync(string providerTemplateId, CancellationToken cancellationToken)
    {
        var parts = providerTemplateId.Split('-');
        if (parts.Length < 4
            || parts[0] != "fake"
            || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var sentAt)
            || parts[2] is not ("a" or "r"))
        {
            return Task.FromResult<Result<WhatsAppTemplateReview>>(Errors.WhatsAppFailed("The fake provider does not know this template id."));
        }

        var decidedAt = DateTimeOffset.FromUnixTimeSeconds(sentAt).AddSeconds(Math.Max(_options.Value.Fake.ApprovalSeconds, 0));
        WhatsAppTemplateReview review;
        if (_clock.UtcNow < decidedAt)
        {
            review = new WhatsAppTemplateReview(WhatsAppReviewStatus.Pending, null);
        }
        else if (parts[2] == "r")
        {
            review = new WhatsAppTemplateReview(WhatsAppReviewStatus.Rejected, "WhatsApp does not allow templates that promise results.");
        }
        else
        {
            review = new WhatsAppTemplateReview(WhatsAppReviewStatus.Approved, null);
        }

        return Task.FromResult<Result<WhatsAppTemplateReview>>(review);
    }

    public Task<WhatsAppSendResult> SendAsync(OutgoingWhatsAppMessage message, CancellationToken cancellationToken)
    {
        if (message.ToPhone.EndsWith("0000", StringComparison.Ordinal))
        {
            return Task.FromResult(WhatsAppSendResult.Permanent("This number is not on WhatsApp."));
        }

        if (message.ToPhone.EndsWith("9999", StringComparison.Ordinal))
        {
            return Task.FromResult(WhatsAppSendResult.Temporary("WhatsApp is busy."));
        }

        _logger.LogInformation(
            "WhatsApp (fake) message {MessageId} to {Phone}: {Body}",
            message.MessageId,
            PhoneNumbers.Mask(message.ToPhone),
            message.Body);

        var providerMessageId = $"fake.{Guid.NewGuid():N}";
        return Task.FromResult(_options.Value.Fake.AutoDeliver
            ? WhatsAppSendResult.Delivered(providerMessageId)
            : WhatsAppSendResult.Sent(providerMessageId));
    }
}
