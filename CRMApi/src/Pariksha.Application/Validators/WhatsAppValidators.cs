using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Messaging;

namespace Pariksha.Application.Validators;

public sealed class SaveTemplateRequestValidator : AbstractValidator<SaveTemplateRequest>
{
    private static readonly string AllowedList = string.Join(", ", TemplateVariables.All.Select(name => $"[{name}]"));

    public SaveTemplateRequestValidator()
    {
        RuleFor(request => request.Name)
            .Must(name => CrmCheck.Length(name) >= TemplateRules.NameMinLength)
                .WithMessage($"Use at least {TemplateRules.NameMinLength} characters, for example “Fee reminder”.")
            .Must(name => CrmCheck.Length(name) <= TemplateRules.NameMaxLength)
                .WithMessage($"Use at most {TemplateRules.NameMaxLength} characters.");

        RuleFor(request => request.Body)
            .Must(body => CrmCheck.Length(body) >= TemplateRules.BodyMinLength)
                .WithMessage($"Write at least {TemplateRules.BodyMinLength} characters. WhatsApp does not accept very short templates.")
            .Must(body => CrmCheck.Length(body) <= TemplateRules.BodyMaxLength)
                .WithMessage($"Use at most {TemplateRules.BodyMaxLength} characters.")
            .Must(body => TemplateRules.HasBalancedBrackets(body))
                .WithMessage("Every [ needs a matching ], and a variable cannot be inside another one.")
            .Custom((body, context) =>
            {
                foreach (var name in TemplateRules.FindUnknownVariables(body))
                {
                    context.AddFailure($"WhatsApp would not accept [{name}]. You can use: {AllowedList}.");
                }
            });
    }
}

public sealed class CreateCampaignRequestValidator : AbstractValidator<CreateCampaignRequest>
{
    public CreateCampaignRequestValidator()
    {
        RuleFor(request => request.Name)
            .Must(name => CrmCheck.Length(name) >= 3).WithMessage("Use at least 3 characters, for example “Fee reminder for overdue students”.")
            .Must(name => CrmCheck.Length(name) <= 80).WithMessage("Use at most 80 characters.");

        RuleFor(request => request.TemplateId)
            .NotEqual(Guid.Empty).WithMessage("Choose a template.");

        RuleFor(request => request.Audience)
            .Must(audience => AudienceKeys.IsValid(audience)).WithMessage("Choose who it goes to.");

        RuleFor(request => request.When)
            .Must(when => CampaignTimings.IsValid(when)).WithMessage("Choose send now, send later or save as a draft.");
    }
}

public sealed class SendLeadWhatsAppRequestValidator : AbstractValidator<SendLeadWhatsAppRequest>
{
    public SendLeadWhatsAppRequestValidator()
    {
        RuleFor(request => request.TemplateId)
            .NotEqual(Guid.Empty).WithMessage("Choose a template.");
    }
}
