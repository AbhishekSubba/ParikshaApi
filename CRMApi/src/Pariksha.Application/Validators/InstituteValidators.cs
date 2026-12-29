using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Validators;

/// <summary>Rules shared by "edit my institute" and "create an institute".</summary>
internal static class InstituteRules
{
    public static readonly string[] Languages = ["en", "hi"];

    public static void Name<T>(IRuleBuilder<T, string> rule, string label) =>
        rule.NotEmpty().WithMessage($"Enter the {label}.")
            .MaximumLength(160).WithMessage($"The {label} is too long.");

    public static void Email<T>(IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().WithMessage("Enter an email address.")
            .MaximumLength(254).WithMessage("The email is too long.")
            .Must(value => EmailNormalizer.TryNormalize(value, out _, out _)).WithMessage("Enter a valid email.");

    public static void Phone<T>(IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(20).WithMessage("The phone number is too long.");

    public static void Address<T>(IRuleBuilder<T, string> line1, IRuleBuilder<T, string> city, IRuleBuilder<T, string> state, IRuleBuilder<T, string> pincode)
    {
        line1.NotEmpty().WithMessage("Enter the address.").MaximumLength(200).WithMessage("The address is too long.");
        city.NotEmpty().WithMessage("Enter the city.").MaximumLength(80).WithMessage("The city is too long.");
        state.Must(GstRules.IsValidStateCode).WithMessage("Enter the two-digit GST state code, for example 08 for Rajasthan.");
        pincode.Must(value => value is not null && value.Length == 6 && value.All(char.IsAsciiDigit)).WithMessage("Enter a 6-digit pincode.");
    }

    /// <summary>The GSTIN rules: required when GST registered, correct shape, and the state digits match.</summary>
    public static void Gstin<T>(
        AbstractValidator<T> validator,
        Func<T, bool> isRegistered,
        Func<T, string?> gstin,
        Func<T, string> stateCode)
    {
        validator.RuleFor(request => request).Custom((request, context) =>
        {
            var value = gstin(request);

            if (string.IsNullOrEmpty(value))
            {
                if (isRegistered(request))
                {
                    context.AddFailure("gstin", "Enter the GSTIN, or switch off GST registered.");
                }

                return;
            }

            if (!GstRules.IsValidGstin(value))
            {
                context.AddFailure("gstin", "Enter a valid 15-character GSTIN.");
                return;
            }

            if (!GstRules.GstinMatchesState(value, stateCode(request)))
            {
                context.AddFailure("gstin", "The first two digits of the GSTIN must match the state code.");
            }
        });
    }
}

public sealed class UpdateInstituteRequestValidator : AbstractValidator<UpdateInstituteRequest>
{
    public UpdateInstituteRequestValidator()
    {
        InstituteRules.Name(RuleFor(request => request.Name), "institute name");
        InstituteRules.Name(RuleFor(request => request.LegalName), "legal name");
        InstituteRules.Email(RuleFor(request => request.ContactEmail));
        InstituteRules.Phone(RuleFor(request => request.ContactPhone));
        InstituteRules.Address(
            RuleFor(request => request.AddressLine1),
            RuleFor(request => request.City),
            RuleFor(request => request.StateCode),
            RuleFor(request => request.Pincode));

        RuleFor(request => request.AddressLine2).MaximumLength(200).WithMessage("The address is too long.");
        RuleFor(request => request.LogoUrl)
            .MaximumLength(500).WithMessage("The logo link is too long.")
            .Must(url => string.IsNullOrWhiteSpace(url) || Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
            .WithMessage("The logo must be an https link.");
        RuleFor(request => request.PrimaryColor)
            .Must(color => string.IsNullOrWhiteSpace(color) || color.Length == 7 && color[0] == '#' && color[1..].All(char.IsAsciiHexDigit))
            .WithMessage("Use a colour like #1F4E79.");

        InstituteRules.Gstin(this, request => request.GstRegistered, request => request.Gstin, request => request.StateCode);

        RuleFor(request => request.Timezone)
            .NotEmpty().WithMessage("Choose a timezone.")
            .Must(IsKnownTimeZone).WithMessage("This timezone is not known.");
        RuleFor(request => request.DefaultLanguage)
            .Must(language => InstituteRules.Languages.Contains(language)).WithMessage("Choose English (en) or Hindi (hi).");
    }

    private static bool IsKnownTimeZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(id);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }
}

public sealed class CreateTenantRequestValidator : AbstractValidator<CreateTenantRequest>
{
    public CreateTenantRequestValidator()
    {
        RuleFor(request => request.Slug)
            .Must(SlugRules.IsValid).WithMessage("Use 3 to 40 lower-case letters, digits and single hyphens.")
            .Must(slug => !SlugRules.IsReserved(slug)).WithMessage("This slug is reserved. Choose another.");

        InstituteRules.Name(RuleFor(request => request.Name), "institute name");
        InstituteRules.Name(RuleFor(request => request.LegalName), "legal name");
        RuleFor(request => request.Plan).NotEmpty().WithMessage("Choose a plan.").MaximumLength(40).WithMessage("The plan name is too long.");
        InstituteRules.Email(RuleFor(request => request.ContactEmail));
        InstituteRules.Phone(RuleFor(request => request.ContactPhone));
        InstituteRules.Address(
            RuleFor(request => request.AddressLine1),
            RuleFor(request => request.City),
            RuleFor(request => request.StateCode),
            RuleFor(request => request.Pincode));

        RuleFor(request => request.AddressLine2).MaximumLength(200).WithMessage("The address is too long.");
        InstituteRules.Gstin(this, request => request.GstRegistered, request => request.Gstin, request => request.StateCode);

        RuleFor(request => request.TrialDays).InclusiveBetween(0, 90).WithMessage("A trial is 0 to 90 days.");
        InstituteRules.Name(RuleFor(request => request.AdminName), "admin's name");
        RuleFor(request => request.AdminEmail)
            .NotEmpty().WithMessage("Enter the first admin's Google email.")
            .Must(email => EmailNormalizer.TryNormalize(email, out _, out _)).WithMessage("Enter a valid email.");
    }
}

public sealed class UpdateTenantRequestValidator : AbstractValidator<UpdateTenantRequest>
{
    public UpdateTenantRequestValidator()
    {
        RuleFor(request => request.Plan).NotEmpty().WithMessage("Choose a plan.").MaximumLength(40).WithMessage("The plan name is too long.");
        RuleFor(request => request.Status)
            .Must(TenantStatuses.IsKnown).WithMessage("Choose trial, active or suspended.");
    }
}
