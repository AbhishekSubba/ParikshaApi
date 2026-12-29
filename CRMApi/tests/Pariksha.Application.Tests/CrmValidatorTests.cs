using FluentValidation;
using Pariksha.Application.Dtos;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;

namespace Pariksha.Application.Tests;

/// <summary>The rules each CRM form is held to. The property names are the field names the React forms show errors on.</summary>
public sealed class CrmValidatorTests
{
    private static bool Fails<T>(IValidator<T> validator, T request, string property) =>
        validator.Validate(request).Errors.Any(failure => failure.PropertyName == property);

    private static bool Passes<T>(IValidator<T> validator, T request) => validator.Validate(request).IsValid;

    // ---- Batches and students ----

    private static CreateBatchRequest Batch() => new()
    {
        Name = "JEE 2027 · Nagpur",
        Exam = "jee",
        Schedule = "Mon to Sat, 7:00 am to 1:00 pm",
        TeacherName = "Rajesh Kulkarni",
        StartsOn = new DateOnly(2027, 4, 1),
        Seats = 60,
        FeePerStudent = 108000m,
    };

    [Fact]
    public void A_complete_batch_passes()
    {
        Assert.True(Passes(new CreateBatchRequestValidator(), Batch()));
    }

    [Theory]
    [InlineData("JEE")]
    [InlineData("   JEE ")]
    public void A_batch_name_needs_five_letters(string name)
    {
        Assert.True(Fails(new CreateBatchRequestValidator(), Batch() with { Name = name }, "Name"));
    }

    [Fact]
    public void A_batch_exam_must_be_one_of_the_five_families()
    {
        var validator = new CreateBatchRequestValidator();

        Assert.True(Fails(validator, Batch() with { Exam = "clat" }, "Exam"));
        Assert.True(Passes(validator, Batch() with { Exam = "banking" }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(501)]
    public void A_batch_has_between_one_and_five_hundred_seats(int seats)
    {
        Assert.True(Fails(new CreateBatchRequestValidator(), Batch() with { Seats = seats }, "Seats"));
    }

    [Fact]
    public void A_batch_needs_a_start_day_and_a_whole_paisa_fee()
    {
        var validator = new CreateBatchRequestValidator();

        Assert.True(Fails(validator, Batch() with { StartsOn = null }, "StartsOn"));
        Assert.True(Fails(validator, Batch() with { FeePerStudent = 100.555m }, "FeePerStudent"));
        Assert.True(Fails(validator, Batch() with { FeePerStudent = -1m }, "FeePerStudent"));
        Assert.True(Passes(validator, Batch() with { FeePerStudent = 0m }));
    }

    [Fact]
    public void Adding_students_by_email_needs_valid_addresses_and_a_sane_count()
    {
        var validator = new AddStudentsToBatchRequestValidator();

        Assert.True(Passes(validator, new AddStudentsToBatchRequest { Emails = ["ananya@gmail.com"] }));
        Assert.True(Fails(validator, new AddStudentsToBatchRequest { Emails = [] }, "Emails"));
        Assert.True(Fails(validator, new AddStudentsToBatchRequest { Emails = ["ananya@gmail.com", "not-an-email"] }, "Emails"));
        Assert.True(Fails(validator, new AddStudentsToBatchRequest { Emails = Enumerable.Range(0, 201).Select(n => $"s{n}@gmail.com").ToList() }, "Emails"));
    }

    [Fact]
    public void A_new_student_needs_a_name_and_a_gmail_and_may_have_a_phone()
    {
        var validator = new AddStudentRequestValidator();
        var good = new AddStudentRequest { Name = "Ananya Iyer", Email = "ananya.iyer@gmail.com", Phone = "98765 43210" };

        Assert.True(Passes(validator, good));
        Assert.True(Passes(validator, good with { Phone = null }));
        Assert.True(Fails(validator, good with { Name = "A" }, "Name"));
        Assert.True(Fails(validator, good with { Email = "ananya" }, "Email"));
        Assert.True(Fails(validator, good with { Phone = "12345" }, "Phone"));
    }

    // ---- Leads ----

    private static CreateLeadRequest Lead() => new()
    {
        Name = "Rahul Verma",
        Phone = "9876543210",
        ProgramId = "jee-main",
        Level = "class-12",
        TargetYear = 2028,
        Source = "instagram",
        CounsellorId = CrmTestData.CounsellorId,
        CourseFee = 108000m,
    };

    [Fact]
    public void A_complete_lead_passes()
    {
        Assert.True(Passes(new CreateLeadRequestValidator(), Lead()));
    }

    [Theory]
    [InlineData("1234567890")]
    [InlineData("98765")]
    [InlineData("")]
    [InlineData("abcdefghij")]
    public void A_lead_phone_must_be_an_indian_mobile_number(string phone)
    {
        Assert.True(Fails(new CreateLeadRequestValidator(), Lead() with { Phone = phone }, "Phone"));
    }

    [Theory]
    [InlineData("+91 98765-43210")]
    [InlineData("098765 43210")]
    public void A_lead_phone_may_be_written_in_the_usual_ways(string phone)
    {
        Assert.True(Passes(new CreateLeadRequestValidator(), Lead() with { Phone = phone }));
    }

    [Theory]
    [InlineData(999.99)]
    [InlineData(500001.0)]
    [InlineData(100000.555)]
    public void A_lead_fee_is_between_one_thousand_and_five_lakh_in_whole_paise(double fee)
    {
        Assert.True(Fails(new CreateLeadRequestValidator(), Lead() with { CourseFee = (decimal)fee }, "CourseFee"));
    }

    [Fact]
    public void A_lead_keeps_to_the_lists_the_screen_offers()
    {
        var validator = new CreateLeadRequestValidator();

        Assert.True(Fails(validator, Lead() with { Source = "newspaper" }, "Source"));
        Assert.True(Fails(validator, Lead() with { Level = "class-9" }, "Level"));
        Assert.True(Fails(validator, Lead() with { ProgramId = "" }, "ProgramId"));
        Assert.True(Fails(validator, Lead() with { CounsellorId = Guid.Empty }, "CounsellorId"));
        Assert.True(Fails(validator, Lead() with { TargetYear = 1999 }, "TargetYear"));
        Assert.True(Passes(validator, Lead() with { TargetYear = null }));
    }

    [Fact]
    public void A_lead_email_is_optional_but_must_be_valid_when_given()
    {
        var validator = new CreateLeadRequestValidator();

        Assert.True(Passes(validator, Lead() with { Email = null }));
        Assert.True(Passes(validator, Lead() with { Email = "rahul.verma@gmail.com" }));
        Assert.True(Fails(validator, Lead() with { Email = "rahul@" }, "Email"));
    }

    [Fact]
    public void A_lead_follow_up_must_be_a_date_and_time()
    {
        var validator = new CreateLeadRequestValidator();

        Assert.True(Passes(validator, Lead() with { FollowUpAt = "2026-12-06T10:00" }));
        Assert.True(Passes(validator, Lead() with { FollowUpAt = null }));
        Assert.True(Fails(validator, Lead() with { FollowUpAt = "tomorrow morning" }, "FollowUpAt"));
    }

    [Fact]
    public void Moving_a_lead_needs_a_known_stage()
    {
        var validator = new MoveLeadRequestValidator();

        Assert.True(Passes(validator, new MoveLeadRequest { Stage = "admitted" }));
        Assert.True(Passes(validator, new MoveLeadRequest { Stage = "demo-booked" }));
        Assert.True(Fails(validator, new MoveLeadRequest { Stage = "won" }, "Stage"));
    }

    [Fact]
    public void A_lost_lead_needs_a_reason_and_the_other_reason_needs_a_note()
    {
        var validator = new MoveLeadRequestValidator();

        Assert.True(Fails(validator, new MoveLeadRequest { Stage = "lost" }, "LostReason"));
        Assert.True(Fails(validator, new MoveLeadRequest { Stage = "lost", LostReason = "bored" }, "LostReason"));
        Assert.True(Passes(validator, new MoveLeadRequest { Stage = "lost", LostReason = "fees-too-high" }));
        Assert.True(Fails(validator, new MoveLeadRequest { Stage = "lost", LostReason = "other" }, "LostNote"));
        Assert.True(Passes(validator, new MoveLeadRequest { Stage = "lost", LostReason = "other", LostNote = "Moved abroad" }));
    }

    [Fact]
    public void A_reason_is_not_asked_for_when_the_lead_is_not_lost()
    {
        Assert.True(Passes(new MoveLeadRequestValidator(), new MoveLeadRequest { Stage = "contacted" }));
    }

    // ---- The quote ----

    private static UpdateQuoteRequest Quote() => new()
    {
        CourseFee = 108000m,
        ScholarshipPercent = 10m,
        AdmissionPayment = 40000m,
        InstalmentCount = 3,
    };

    [Fact]
    public void A_sound_quote_passes()
    {
        Assert.True(Passes(new UpdateQuoteRequestValidator(), Quote()));
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(31.0)]
    public void A_scholarship_is_zero_to_thirty_percent(double percent)
    {
        Assert.True(Fails(new UpdateQuoteRequestValidator(), Quote() with { ScholarshipPercent = (decimal)percent }, "ScholarshipPercent"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void A_quote_has_one_to_six_payments(int count)
    {
        Assert.True(Fails(new UpdateQuoteRequestValidator(), Quote() with { InstalmentCount = count }, "InstalmentCount"));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(97200.0)]
    [InlineData(150000.0)]
    public void The_first_payment_is_more_than_zero_and_less_than_the_fee_to_pay(double first)
    {
        // The fee to pay is 108000 less 10 percent, which is 97200.
        Assert.True(Fails(new UpdateQuoteRequestValidator(), Quote() with { AdmissionPayment = (decimal)first }, "AdmissionPayment"));
    }

    [Fact]
    public void A_single_payment_quote_does_not_look_at_the_first_payment()
    {
        Assert.True(Passes(new UpdateQuoteRequestValidator(), Quote() with { InstalmentCount = 1, AdmissionPayment = 0m }));
    }

    // ---- Notes, calls and follow-ups ----

    [Fact]
    public void A_note_needs_a_few_words()
    {
        var validator = new AddLeadEventRequestValidator();

        Assert.True(Passes(validator, new AddLeadEventRequest { Kind = "note", Text = "Father works at the railways" }));
        Assert.True(Fails(validator, new AddLeadEventRequest { Kind = "note", Text = "ok" }, "Text"));
        Assert.True(Fails(validator, new AddLeadEventRequest { Kind = "note", Text = new string('x', 601) }, "Text"));
        Assert.True(Fails(validator, new AddLeadEventRequest { Kind = "email", Text = "Sent the brochure" }, "Kind"));
    }

    [Fact]
    public void A_call_needs_an_outcome_and_the_minutes()
    {
        var validator = new AddLeadEventRequestValidator();
        var call = new AddLeadEventRequest { Kind = "call", Text = "Talked about fees", Outcome = "spoke", Minutes = 12 };

        Assert.True(Passes(validator, call));
        Assert.True(Fails(validator, call with { Outcome = null }, "Outcome"));
        Assert.True(Fails(validator, call with { Outcome = "hung-up" }, "Outcome"));
        Assert.True(Fails(validator, call with { Minutes = 181 }, "Minutes"));
        Assert.True(Fails(validator, call with { Minutes = null }, "Minutes"));
    }

    [Fact]
    public void A_follow_up_needs_a_kind_and_a_date()
    {
        var validator = new ScheduleFollowUpRequestValidator();
        var good = new ScheduleFollowUpRequest { Kind = "call", DueAt = "2026-12-06T10:00", Note = "Ask about the demo" };

        Assert.True(Passes(validator, good));
        Assert.True(Fails(validator, good with { Kind = "sms" }, "Kind"));
        Assert.True(Fails(validator, good with { DueAt = "soon" }, "DueAt"));
        Assert.True(Fails(validator, good with { Note = new string('x', 601) }, "Note"));
    }

    // ---- Fees and payments ----

    private static RecordPaymentRequest Payment() => new()
    {
        Amount = 25000m,
        Mode = "cash",
        PaidOn = new DateOnly(2026, 12, 5),
    };

    [Fact]
    public void A_cash_payment_in_whole_rupees_passes()
    {
        Assert.True(Passes(new RecordPaymentRequestValidator(), Payment()));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    [InlineData(100.5)]
    [InlineData(10000001.0)]
    public void A_payment_is_a_positive_number_of_whole_rupees(double amount)
    {
        Assert.True(Fails(new RecordPaymentRequestValidator(), Payment() with { Amount = (decimal)amount }, "Amount"));
    }

    [Fact]
    public void A_payment_is_written_down_with_a_known_mode_and_a_date()
    {
        var validator = new RecordPaymentRequestValidator();

        Assert.True(Fails(validator, Payment() with { Mode = "online" }, "Mode"));
        Assert.True(Fails(validator, Payment() with { Mode = "barter" }, "Mode"));
        Assert.True(Fails(validator, Payment() with { PaidOn = null }, "PaidOn"));
    }

    [Fact]
    public void A_cheque_or_a_bank_transfer_needs_a_reference()
    {
        var validator = new RecordPaymentRequestValidator();

        Assert.True(Fails(validator, Payment() with { Mode = "cheque" }, "Reference"));
        Assert.True(Fails(validator, Payment() with { Mode = "bank-transfer", Reference = "ab" }, "Reference"));
        Assert.True(Passes(validator, Payment() with { Mode = "cheque", Reference = "004512" }));
        Assert.True(Passes(validator, Payment() with { Mode = "upi" }));
    }

    [Fact]
    public void A_refund_reason_is_short()
    {
        var validator = new RefundRequestValidator();

        Assert.True(Passes(validator, new RefundRequest()));
        Assert.True(Passes(validator, new RefundRequest { Reason = "Student left the city" }));
        Assert.True(Fails(validator, new RefundRequest { Reason = new string('x', 301) }, "Reason"));
    }

    [Fact]
    public void A_checkout_for_a_series_needs_the_series()
    {
        var validator = new CheckoutRequestValidator();

        Assert.True(Passes(validator, new CheckoutRequest { Kind = "series", SeriesSlug = "jee-main-2027" }));
        Assert.True(Fails(validator, new CheckoutRequest { Kind = "series" }, "SeriesSlug"));
        Assert.True(Fails(validator, new CheckoutRequest { Kind = "gift" }, "Kind"));
    }

    [Fact]
    public void A_checkout_for_a_fee_may_name_an_amount()
    {
        var validator = new CheckoutRequestValidator();

        Assert.True(Passes(validator, new CheckoutRequest { Kind = "fee" }));
        Assert.True(Passes(validator, new CheckoutRequest { Kind = "fee", Amount = 32500m }));
        Assert.True(Fails(validator, new CheckoutRequest { Kind = "fee", Amount = 0m }, "Amount"));
        Assert.True(Fails(validator, new CheckoutRequest { Kind = "fee", Amount = 10.555m }, "Amount"));
    }

    [Fact]
    public void A_payment_check_needs_all_four_pieces()
    {
        var validator = new VerifyPaymentRequestValidator();
        var good = new VerifyPaymentRequest
        {
            PaymentId = CrmTestData.PaymentId,
            RazorpayOrderId = "order_Nx1",
            RazorpayPaymentId = "pay_Nx1",
            RazorpaySignature = "abc123",
        };

        Assert.True(Passes(validator, good));
        Assert.True(Fails(validator, good with { PaymentId = Guid.Empty }, "PaymentId"));
        Assert.True(Fails(validator, good with { RazorpayOrderId = "" }, "RazorpayOrderId"));
        Assert.True(Fails(validator, good with { RazorpayPaymentId = "" }, "RazorpayPaymentId"));
        Assert.True(Fails(validator, good with { RazorpaySignature = "" }, "RazorpaySignature"));
    }

    // ---- Razorpay keys ----

    [Theory]
    [InlineData("rzp_test_AbCdEfGh123456", true)]
    [InlineData("rzp_live_AbCdEfGh123456", true)]
    [InlineData("rzp_prod_AbCdEfGh123456", false)]
    [InlineData("AbCdEfGh123456", false)]
    [InlineData("rzp_test_short", false)]
    [InlineData("", false)]
    public void The_key_id_has_the_shape_razorpay_gives(string keyId, bool valid)
    {
        var request = new UpdatePaymentSettingsRequest { KeyId = keyId };

        Assert.Equal(valid, Passes(new UpdatePaymentSettingsRequestValidator(), request));
    }

    [Fact]
    public void The_secrets_may_be_left_out_but_not_left_too_short()
    {
        var validator = new UpdatePaymentSettingsRequestValidator();
        var good = new UpdatePaymentSettingsRequest { KeyId = "rzp_test_AbCdEfGh123456" };

        Assert.True(Passes(validator, good));
        Assert.True(Passes(validator, good with { KeySecret = "s3cr3t-key-value", WebhookSecret = "whsec-1234567890" }));
        Assert.True(Fails(validator, good with { KeySecret = "short" }, "KeySecret"));
        Assert.True(Fails(validator, good with { WebhookSecret = "short" }, "WebhookSecret"));
    }
}
