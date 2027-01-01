using System.Text.RegularExpressions;
using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Validators;

internal static class CrmCheck
{
    public static readonly IReadOnlyList<string> ExamFamilies = ["jee", "neet", "upsc", "ssc", "banking"];

    public static bool HasAtMostTwoDecimals(decimal value) => decimal.Round(value, 2) == value;

    public static bool IsEmail(string? value) => EmailNormalizer.TryNormalize(value, out _, out _);

    public static int Length(string? value) => (value ?? string.Empty).Trim().Length;
}

public sealed class CreateBatchRequestValidator : AbstractValidator<CreateBatchRequest>
{
    public CreateBatchRequestValidator()
    {
        RuleFor(request => request.Name)
            .Must(name => CrmCheck.Length(name) >= 5).WithMessage("Use at least 5 characters, for example “JEE 2027 · Nagpur”.")
            .Must(name => CrmCheck.Length(name) <= 80).WithMessage("Use at most 80 characters.");

        RuleFor(request => request.Exam)
            .Must(exam => CrmCheck.ExamFamilies.Contains(exam)).WithMessage("Choose JEE, NEET, UPSC, SSC or Banking.");

        RuleFor(request => request.Schedule)
            .Must(schedule => CrmCheck.Length(schedule) > 0).WithMessage("Write when the batch meets, for example “Mon to Sat, 7:00 am to 1:00 pm”.")
            .Must(schedule => CrmCheck.Length(schedule) <= 120).WithMessage("Use at most 120 characters.");

        RuleFor(request => request.TeacherName)
            .Must(name => CrmCheck.Length(name) > 0).WithMessage("Enter the lead teacher.")
            .Must(name => CrmCheck.Length(name) <= 80).WithMessage("Use at most 80 characters.");

        RuleFor(request => request.StartsOn)
            .NotNull().WithMessage("Choose the day the batch starts.");

        RuleFor(request => request.Seats)
            .InclusiveBetween(1, 500).WithMessage("Enter between 1 and 500 seats.");

        RuleFor(request => request.FeePerStudent)
            .InclusiveBetween(0m, 10_000_000m).WithMessage("Enter the fee for one student. Use 0 if there is none.")
            .Must(CrmCheck.HasAtMostTwoDecimals).WithMessage("Use at most two decimals.");

        RuleFor(request => request.SeriesIds)
            .Must(ids => ids is null || ids.Count <= 20).WithMessage("A batch can give at most 20 series.");
    }
}

public sealed class AddStudentsToBatchRequestValidator : AbstractValidator<AddStudentsToBatchRequest>
{
    public AddStudentsToBatchRequestValidator()
    {
        RuleFor(request => request.Emails)
            .Must(emails => emails is { Count: > 0 }).WithMessage("Enter at least one Gmail address.")
            .Must(emails => emails is null || emails.Count <= 200).WithMessage("Add at most 200 students at a time.")
            .Must(emails => emails is null || emails.All(CrmCheck.IsEmail)).WithMessage("One of the addresses is not a valid email.");
    }
}

public sealed class AddStudentRequestValidator : AbstractValidator<AddStudentRequest>
{
    public AddStudentRequestValidator()
    {
        RuleFor(request => request.Name)
            .Must(name => CrmCheck.Length(name) >= 2).WithMessage("Enter the student's full name.")
            .Must(name => CrmCheck.Length(name) <= 120).WithMessage("Use at most 120 characters.");

        RuleFor(request => request.Email)
            .Must(CrmCheck.IsEmail).WithMessage("Enter the Gmail address the student will sign in with.");

        RuleFor(request => request.Phone)
            .Must(phone => string.IsNullOrWhiteSpace(phone) || PhoneNumbers.TryNormalize(phone, out _))
            .WithMessage("Enter a 10-digit mobile number that starts with 6, 7, 8 or 9.");

        RuleFor(request => request.City)
            .Must(city => CrmCheck.Length(city) <= 80).WithMessage("Use at most 80 characters.");

        RuleFor(request => request.SeriesIds)
            .Must(ids => ids is null || ids.Count <= 20).WithMessage("Choose at most 20 series.");
    }
}

public sealed class CreateLeadRequestValidator : AbstractValidator<CreateLeadRequest>
{
    public CreateLeadRequestValidator()
    {
        RuleFor(request => request.Name)
            .Must(name => CrmCheck.Length(name) >= 2).WithMessage("Enter the name of the student or the parent.")
            .Must(name => CrmCheck.Length(name) <= 120).WithMessage("Use at most 120 characters.");

        RuleFor(request => request.Phone)
            .Must(phone => PhoneNumbers.TryNormalize(phone, out _))
            .WithMessage("Enter a 10-digit mobile number that starts with 6, 7, 8 or 9.");

        RuleFor(request => request.Email)
            .Must(email => string.IsNullOrWhiteSpace(email) || CrmCheck.IsEmail(email))
            .WithMessage("Enter a valid email address.");

        RuleFor(request => request.City).Must(city => CrmCheck.Length(city) <= 80).WithMessage("Use at most 80 characters.");
        RuleFor(request => request.ParentName).Must(name => CrmCheck.Length(name) <= 120).WithMessage("Use at most 120 characters.");
        RuleFor(request => request.ReferredBy).Must(name => CrmCheck.Length(name) <= 120).WithMessage("Use at most 120 characters.");
        RuleFor(request => request.PreferredBatch).Must(name => CrmCheck.Length(name) <= 120).WithMessage("Use at most 120 characters.");

        RuleFor(request => request.ProgramId)
            .Must(program => CrmCheck.Length(program) > 0).WithMessage("Choose the exam.");

        RuleFor(request => request.Level)
            .Must(LeadLevels.IsValid).WithMessage("Choose the class the student is in.");

        RuleFor(request => request.TargetYear)
            .Must(year => year is null || year is >= 2000 and <= 2100).WithMessage("Enter a year such as 2028.");

        RuleFor(request => request.Source)
            .Must(LeadSources.IsValid).WithMessage("Choose where the lead came from.");

        RuleFor(request => request.CounsellorId)
            .NotEmpty().WithMessage("Choose who will look after this lead.");

        RuleFor(request => request.CourseFee)
            .InclusiveBetween(CrmLimits.MinCourseFee, CrmLimits.MaxCourseFee).WithMessage("Enter a fee between ₹1,000 and ₹5,00,000.")
            .Must(CrmCheck.HasAtMostTwoDecimals).WithMessage("Use at most two decimals.");

        RuleFor(request => request.FollowUpAt)
            .Must(value => string.IsNullOrWhiteSpace(value) || IndiaTime.TryParseDateTime(value, out _))
            .WithMessage("Choose a date and time.");
    }
}

public sealed class MoveLeadRequestValidator : AbstractValidator<MoveLeadRequest>
{
    public MoveLeadRequestValidator()
    {
        RuleFor(request => request.Stage)
            .Must(LeadStages.IsValid).WithMessage("Choose a stage.");

        When(request => request.Stage == LeadStages.Lost, () =>
        {
            RuleFor(request => request.LostReason)
                .Must(LostReasons.IsValid).WithMessage("Say why the lead was lost.");

            RuleFor(request => request.LostNote)
                .Must(note => CrmCheck.Length(note) > 0)
                .When(request => request.LostReason == LostReasons.Other)
                .WithMessage("Write a few words about the reason.");
        });

        RuleFor(request => request.LostNote)
            .Must(note => CrmCheck.Length(note) <= CrmLimits.NoteMaxLength)
            .WithMessage($"Keep it under {CrmLimits.NoteMaxLength} characters.");
    }
}

public sealed class UpdateQuoteRequestValidator : AbstractValidator<UpdateQuoteRequest>
{
    public UpdateQuoteRequestValidator()
    {
        RuleFor(request => request.CourseFee)
            .InclusiveBetween(CrmLimits.MinCourseFee, CrmLimits.MaxCourseFee).WithMessage("Enter a fee between ₹1,000 and ₹5,00,000.")
            .Must(CrmCheck.HasAtMostTwoDecimals).WithMessage("Use at most two decimals.");

        RuleFor(request => request.ScholarshipPercent)
            .InclusiveBetween(0m, CrmLimits.MaxScholarshipPercent)
            .WithMessage($"A scholarship can be 0 to {CrmLimits.MaxScholarshipPercent:0} percent.")
            .Must(CrmCheck.HasAtMostTwoDecimals).WithMessage("Use at most two decimals.");

        RuleFor(request => request.InstalmentCount)
            .InclusiveBetween(1, CrmLimits.MaxQuoteInstalments).WithMessage($"Choose 1 to {CrmLimits.MaxQuoteInstalments} payments.");

        RuleFor(request => request.AdmissionPayment)
            .Must((request, first) => first >= 1m && first < FeeMath.Payable(request.CourseFee, request.ScholarshipPercent))
            .When(request => request.InstalmentCount > 1)
            .WithMessage("The first payment must be more than zero and less than the fee to pay.")
            .Must(CrmCheck.HasAtMostTwoDecimals).WithMessage("Use at most two decimals.");
    }
}

public sealed class AddLeadEventRequestValidator : AbstractValidator<AddLeadEventRequest>
{
    public AddLeadEventRequestValidator()
    {
        RuleFor(request => request.Kind)
            .Must(kind => kind is LeadEventCodes.Note or LeadEventCodes.Call).WithMessage("Choose a note or a call.");

        RuleFor(request => request.Text)
            .Must(text => CrmCheck.Length(text) >= CrmLimits.NoteMinLength).WithMessage("Write a few words.")
            .Must(text => CrmCheck.Length(text) <= CrmLimits.NoteMaxLength).WithMessage($"Keep it under {CrmLimits.NoteMaxLength} characters.");

        When(request => request.Kind == LeadEventCodes.Call, () =>
        {
            RuleFor(request => request.Outcome)
                .Must(CallOutcomes.IsValid).WithMessage("Choose how the call went.");

            RuleFor(request => request.Minutes)
                .Must(minutes => minutes is >= 0 and <= CrmLimits.MaxCallMinutes)
                .WithMessage($"Enter the minutes, from 0 to {CrmLimits.MaxCallMinutes}.");
        });
    }
}

public sealed class ScheduleFollowUpRequestValidator : AbstractValidator<ScheduleFollowUpRequest>
{
    public ScheduleFollowUpRequestValidator()
    {
        RuleFor(request => request.Kind)
            .Must(FollowUpKinds.IsValid).WithMessage("Choose a call, a chat, a visit or a demo class.");

        RuleFor(request => request.DueAt)
            .Must(value => IndiaTime.TryParseDateTime(value, out _)).WithMessage("Choose a date and time.");

        RuleFor(request => request.Note)
            .Must(note => CrmCheck.Length(note) <= CrmLimits.NoteMaxLength).WithMessage($"Keep it under {CrmLimits.NoteMaxLength} characters.");
    }
}

public sealed class RecordPaymentRequestValidator : AbstractValidator<RecordPaymentRequest>
{
    public RecordPaymentRequestValidator()
    {
        RuleFor(request => request.Amount)
            .GreaterThan(0m).WithMessage("Enter the amount in whole rupees.")
            .LessThanOrEqualTo(CrmLimits.MaxPayment).WithMessage("Enter a smaller amount.")
            .Must(amount => amount == decimal.Truncate(amount)).WithMessage("Enter the amount in whole rupees.");

        RuleFor(request => request.Mode)
            .Must(PaymentModes.IsRecorded).WithMessage("Choose how the money was paid.");

        RuleFor(request => request.PaidOn)
            .NotNull().WithMessage("Choose the date of payment.");

        RuleFor(request => request.Reference)
            .Must(reference => CrmCheck.Length(reference) <= 80).WithMessage("Use at most 80 characters.");

        RuleFor(request => request.Reference)
            .Must(reference => CrmCheck.Length(reference) >= 4)
            .When(request => request.Mode is "cheque" or "bank-transfer")
            .WithMessage("Enter the cheque number or the bank reference.");
    }
}

public sealed class RefundRequestValidator : AbstractValidator<RefundRequest>
{
    public RefundRequestValidator()
    {
        RuleFor(request => request.Reason)
            .Must(reason => CrmCheck.Length(reason) <= 300).WithMessage("Use at most 300 characters.");
    }
}

public sealed class CheckoutRequestValidator : AbstractValidator<CheckoutRequest>
{
    public CheckoutRequestValidator()
    {
        RuleFor(request => request.Kind)
            .Must(kind => kind is PaymentKinds.Series or PaymentKinds.Fee or PaymentKinds.Plan).WithMessage("Choose what you are paying for.");

        RuleFor(request => request.SeriesSlug)
            .Must(slug => CrmCheck.Length(slug) > 0).When(request => request.Kind == PaymentKinds.Series)
            .WithMessage("Choose the test series.");

        RuleFor(request => request.PlanId)
            .Must(id => id is { } value && value != Guid.Empty).When(request => request.Kind == PaymentKinds.Plan)
            .WithMessage("Choose the yearly plan.");

        RuleFor(request => request.CouponCode)
            .Must(code => CrmCheck.Length(code) <= 20).WithMessage("This code is not valid.");

        RuleFor(request => request.Amount)
            .Must(amount => amount is null || (amount > 0m && amount <= CrmLimits.MaxPayment && CrmCheck.HasAtMostTwoDecimals(amount.Value)))
            .WithMessage("Enter a valid amount.");
    }
}

public sealed class VerifyPaymentRequestValidator : AbstractValidator<VerifyPaymentRequest>
{
    public VerifyPaymentRequestValidator()
    {
        RuleFor(request => request.PaymentId).NotEmpty().WithMessage("The payment is missing.");

        RuleFor(request => request.RazorpayOrderId)
            .Must(id => CrmCheck.Length(id) is > 0 and <= 64).WithMessage("The Razorpay order is missing.");

        RuleFor(request => request.RazorpayPaymentId)
            .Must(id => CrmCheck.Length(id) is > 0 and <= 64).WithMessage("The Razorpay payment is missing.");

        RuleFor(request => request.RazorpaySignature)
            .Must(signature => CrmCheck.Length(signature) is > 0 and <= 128).WithMessage("The signature is missing.");
    }
}

public sealed partial class UpdatePaymentSettingsRequestValidator : AbstractValidator<UpdatePaymentSettingsRequest>
{
    [GeneratedRegex("^rzp_(test|live)_[A-Za-z0-9]{8,32}$")]
    private static partial Regex KeyIdPattern();

    public UpdatePaymentSettingsRequestValidator()
    {
        RuleFor(request => request.KeyId)
            .Must(keyId => KeyIdPattern().IsMatch((keyId ?? string.Empty).Trim()))
            .WithMessage("The key id starts with rzp_test_ or rzp_live_. Copy it from Razorpay's dashboard.");

        RuleFor(request => request.KeySecret)
            .Must(secret => secret is null || secret.Trim().Length is >= 8 and <= 128)
            .WithMessage("Paste the key secret from Razorpay's dashboard.");

        RuleFor(request => request.WebhookSecret)
            .Must(secret => secret is null || secret.Trim().Length is >= 8 and <= 128)
            .WithMessage("Use 8 to 128 characters. The same text goes into Razorpay's webhook settings.");
    }
}
