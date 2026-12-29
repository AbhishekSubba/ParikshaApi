using Pariksha.Application.Common;

namespace Pariksha.Application.Abstractions;

/// <summary>A message to one phone, as the provider needs it.</summary>
/// <param name="MessageId">Our id for the message, so a support person can match the two sides.</param>
/// <param name="ToPhone">Ten digits, without the country code.</param>
/// <param name="Body">The text with the person's details filled in.</param>
/// <param name="TemplateName">The name we gave the template.</param>
/// <param name="ProviderTemplateId">WhatsApp's id for the approved template, when it was sent for approval.</param>
/// <param name="Variables">The values of the template's variables, for a provider that sends a template and its values.</param>
public sealed record OutgoingWhatsAppMessage(
    Guid MessageId,
    Guid TenantId,
    string ToPhone,
    string Body,
    string TemplateName,
    string? ProviderTemplateId,
    IReadOnlyDictionary<string, string> Variables);

/// <summary>What happened when the provider was asked to send.</summary>
public enum WhatsAppSendStatus
{
    /// <summary>The provider took the message. Delivery is reported later.</summary>
    Sent,

    /// <summary>The provider took it and says it reached the phone.</summary>
    Delivered,

    /// <summary>It did not work now but may later: the provider was busy, the network failed, a rate limit was hit.</summary>
    TemporaryFailure,

    /// <summary>It will never work: the number is not on WhatsApp, the template was refused.</summary>
    PermanentFailure,
}

public sealed record WhatsAppSendResult(WhatsAppSendStatus Status, string? ProviderMessageId, string? Error)
{
    public static WhatsAppSendResult Sent(string providerMessageId) => new(WhatsAppSendStatus.Sent, providerMessageId, null);

    public static WhatsAppSendResult Delivered(string providerMessageId) => new(WhatsAppSendStatus.Delivered, providerMessageId, null);

    public static WhatsAppSendResult Temporary(string error) => new(WhatsAppSendStatus.TemporaryFailure, null, error);

    public static WhatsAppSendResult Permanent(string error) => new(WhatsAppSendStatus.PermanentFailure, null, error);

    public bool IsAccepted => Status is WhatsAppSendStatus.Sent or WhatsAppSendStatus.Delivered;
}

public enum WhatsAppReviewStatus
{
    Pending,
    Approved,
    Rejected,
}

/// <summary>WhatsApp's answer about a template. Reason is given when it said no.</summary>
public sealed record WhatsAppTemplateReview(WhatsAppReviewStatus Status, string? Reason);

/// <summary>
/// The part of WhatsApp we use. Behind an interface so a real provider can be plugged in without touching the rest, and so tests and
/// development never message real people. The one that ships logs messages and approves templates after a short wait.
/// </summary>
public interface IWhatsAppProvider
{
    /// <summary>Sends a template for approval. On success, WhatsApp's id for it. A failure is tried again by the next review run.</summary>
    Task<Result<string>> SubmitTemplateAsync(string name, string body, IReadOnlyList<string> variables, CancellationToken cancellationToken);

    /// <summary>Asks whether WhatsApp has answered about a template that was sent for approval.</summary>
    Task<Result<WhatsAppTemplateReview>> GetTemplateReviewAsync(string providerTemplateId, CancellationToken cancellationToken);

    /// <summary>
    /// Sends one message. Failures are returned, not thrown, so the caller can tell "try again" from "give up". An exception means
    /// something unexpected and is treated as a temporary failure by the worker.
    /// </summary>
    Task<WhatsAppSendResult> SendAsync(OutgoingWhatsAppMessage message, CancellationToken cancellationToken);
}
