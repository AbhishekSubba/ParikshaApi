namespace Pariksha.Application.Common;

/// <summary>Every error the API can return, in one place. The codes match the React app.</summary>
public static class Errors
{
    public static Error Validation(IReadOnlyDictionary<string, string[]> details) =>
        new("VALIDATION_FAILED", "Some details need your attention.", ErrorType.Validation, details);

    public static Error ValidationField(string field, string message) =>
        Validation(new Dictionary<string, string[]> { [field] = [message] });

    // Sign-in and tokens
    public static Error InvalidGoogleToken { get; } =
        new("INVALID_GOOGLE_TOKEN", "We could not verify your Google sign-in. Please try again.", ErrorType.Unauthorized);

    public static Error EmailNotVerified { get; } =
        new("EMAIL_NOT_VERIFIED", "Your Google account email is not verified.", ErrorType.Unauthorized);

    public static Error AccountNotFound { get; } =
        new("ACCOUNT_NOT_FOUND", "We could not find an account for this email.", ErrorType.NotFound);

    public static Error GoogleAccountMismatch { get; } =
        new("GOOGLE_ACCOUNT_MISMATCH", "This email is linked to a different Google account. Write to support for help.", ErrorType.Forbidden);

    public static Error AccountDisabled { get; } =
        new("ACCOUNT_DISABLED", "This account has been disabled. Write to support for help.", ErrorType.Forbidden);

    public static Error InstituteSuspended { get; } =
        new("PLATFORM_SUSPENDED", "Pariksha4U is not open right now. Please try again later.", ErrorType.Forbidden);

    public static Error InvalidRefreshToken { get; } =
        new("INVALID_REFRESH_TOKEN", "Your session has ended. Please sign in again.", ErrorType.Unauthorized);

    public static Error RefreshTokenReused { get; } =
        new("REFRESH_TOKEN_REUSED", "Your session was closed for your safety. Please sign in again.", ErrorType.Unauthorized);

    public static Error Unauthenticated { get; } =
        new("UNAUTHENTICATED", "Please sign in to continue.", ErrorType.Unauthorized);

    public static Error Forbidden { get; } =
        new("FORBIDDEN", "You do not have permission to do this.", ErrorType.Forbidden);

    // Tenancy
    public static Error TenantRequired { get; } =
        new("TENANT_REQUIRED", "The platform is not set up yet. Restart the API and try again.", ErrorType.BadRequest);

    public static Error InstituteNotFound { get; } =
        new("PLATFORM_NOT_FOUND", "We could not find the platform's own record.", ErrorType.NotFound);

    // People
    public static Error EmailTaken =>
        ValidationField("email", "This email is already on the list.");

    public static Error StaffNotFound { get; } =
        new("STAFF_NOT_FOUND", "We could not find this person.", ErrorType.NotFound);

    public static Error CannotChangeOwnRole { get; } =
        new("CANNOT_CHANGE_OWN_ROLE", "You cannot change your own role.", ErrorType.Conflict);

    /// <summary>Only the SuperAdmin stands above an Admin.</summary>
    public static Error OnlySuperAdmin { get; } =
        new("ONLY_SUPER_ADMIN", "Only the super admin can add, change or remove an admin.", ErrorType.Forbidden);

    public static Error CannotRemoveSelf { get; } =
        new("CANNOT_REMOVE_SELF", "You cannot remove yourself.", ErrorType.Conflict);

    // Question bank
    public static Error QuestionNotFound { get; } =
        new("QUESTION_NOT_FOUND", "We could not find this question. It may have been removed.", ErrorType.NotFound);

    /// <summary>The same code and detail shape as the React app's checkQuestion: details.question lists what is missing.</summary>
    public static Error QuestionIncomplete(IReadOnlyList<string> missing) =>
        new("QUESTION_INCOMPLETE", "Some fields need your attention.", ErrorType.Validation,
            new Dictionary<string, string[]> { ["question"] = missing.ToArray() });

    public static Error QuestionLocked { get; } =
        new("QUESTION_LOCKED", "The answer of this question can no longer change, because students have attempted a test that uses it. Save it as a new question instead.", ErrorType.Conflict);

    public static Error SubjectNotAllowed { get; } =
        new("SUBJECT_NOT_ALLOWED", "You can add and change questions only in the subjects you were given.", ErrorType.Forbidden);

    public static Error SubjectNotFound { get; } =
        new("SUBJECT_NOT_FOUND", "We could not find this subject.", ErrorType.NotFound);

    public static Error TopicNotFound { get; } =
        new("TOPIC_NOT_FOUND", "We could not find this topic.", ErrorType.NotFound);

    public static Error TaxonomyInUse { get; } =
        new("TAXONOMY_IN_USE", "Questions still use this. Move or archive them first.", ErrorType.Conflict);

    public static Error NameTaken =>
        ValidationField("name", "This name is already used. Choose another.");

    // Imports
    public static Error ImportExpired { get; } =
        new("IMPORT_EXPIRED", "This upload is no longer available. Upload the file again.", ErrorType.NotFound);

    public static Error FileTooLarge(int megabytes) =>
        new("FILE_TOO_LARGE", $"This file is larger than {megabytes} MB. Split it into smaller files and upload them one at a time.", ErrorType.PayloadTooLarge);

    public static Error FileTypeNotSupported { get; } =
        new("FILE_TYPE_NOT_SUPPORTED", "Upload an Excel file (.xlsx) or a CSV file (.csv).", ErrorType.UnsupportedMediaType);

    public static Error ImportFileUnreadable { get; } =
        new("IMPORT_FILE_UNREADABLE", "We could not read this file. Save it again as .xlsx or .csv and upload it.", ErrorType.Validation);

    public static Error ImportEmpty { get; } =
        new("IMPORT_EMPTY", "We could not find any rows in this file. The first row should be the column names, and the data should start on row 2.", ErrorType.Validation);

    public static Error ImportTooManyRows(int limit) =>
        new("IMPORT_TOO_MANY_ROWS", $"This sheet has more than {limit:N0} rows. Split it into smaller sheets and upload them one at a time.", ErrorType.Validation);

    public static Error ImportColumnsMissing(IReadOnlyList<string> missing) =>
        new("IMPORT_COLUMNS_MISSING",
            $"The sheet is missing {(missing.Count == 1 ? "this column" : "these columns")}: {string.Join(", ", missing)}. Download the template to see the layout.",
            ErrorType.Validation);

    public static Error ImportKindNotSupported { get; } =
        new("IMPORT_KIND_NOT_SUPPORTED", "This kind of import is not available yet.", ErrorType.Validation);

    // Tests, series and access
    public static Error TestNotFound { get; } =
        new("TEST_NOT_FOUND", "We could not find this test. It may have been deleted.", ErrorType.NotFound);

    /// <summary>A teacher works on tests of their own subjects only.</summary>
    public static Error TestNotYourSubject { get; } =
        new("TEST_NOT_YOUR_SUBJECT", "This test has questions or sections outside your subjects. Ask an admin if one of your subjects is missing.", ErrorType.Forbidden);

    public static Error NoSubjectsYet { get; } =
        new("NO_SUBJECTS_YET", "An admin has not chosen your subjects yet. Ask them to do it under Staff and roles.", ErrorType.Forbidden);

    public static Error TestNotApproved { get; } =
        new("TEST_NOT_APPROVED", "An admin has to approve this test before it can go live.", ErrorType.Conflict);

    /// <summary>For example approving a test nobody sent, or sending one that is already waiting.</summary>
    public static Error TestReviewState { get; } =
        new("TEST_REVIEW_STATE", "This test has moved on since you opened it. Load the page again to see where it stands.", ErrorType.Conflict);

    public static Error TestNotLive { get; } =
        new("TEST_NOT_LIVE", "Only a live test can be ended.", ErrorType.Conflict);

    public static Error QuestionInCheckedTest { get; } =
        new("QUESTION_IN_CHECKED_TEST", "This question is in a test that an admin is checking or has approved. Ask an admin to change it.", ErrorType.Conflict);

    // Visitors who have not signed in
    public static Error GuestLimitReached { get; } =
        new("GUEST_LIMIT_REACHED", "You have used all your free papers. Sign in with Google to go on. It is free.", ErrorType.Forbidden);

    public static Error GuestNotAllowed { get; } =
        new("GUEST_NOT_ALLOWED", "Sign in with Google to take this test.", ErrorType.Forbidden);

    public static Error AccountRemoved { get; } =
        new("ACCOUNT_REMOVED", "This account was removed. Write to support if you think that is a mistake.", ErrorType.Forbidden);

    public static Error TestChanged { get; } =
        new("TEST_CHANGED", "This test was changed after you opened it. Load the page again and check the new version.", ErrorType.Conflict);

    // Applying to teach
    public static Error ApplicationPending { get; } =
        new("APPLICATION_PENDING", "Your application is with us already. An admin will answer it.", ErrorType.Conflict);

    public static Error ApplicationNotAllowed { get; } =
        new("APPLICATION_NOT_ALLOWED", "Only a student account can apply to teach.", ErrorType.Forbidden);

    public static Error ApplicationNotFound { get; } =
        new("APPLICATION_NOT_FOUND", "We could not find this application.", ErrorType.NotFound);

    public static Error ApplicationDecided { get; } =
        new("APPLICATION_DECIDED", "Someone has already decided on this application. Load the page again.", ErrorType.Conflict);

    // The SuperAdmin's delete and restore
    public static Error ItemNotFound { get; } =
        new("ITEM_NOT_FOUND", "We could not find this. It may have been deleted or brought back already.", ErrorType.NotFound);

    public static Error ItemProtected { get; } =
        new("ITEM_PROTECTED", "A super admin cannot be deleted.", ErrorType.Conflict);

    public static Error RestoreConflict { get; } =
        new("RESTORE_CONFLICT", "Something in use now has the same email, name, phone or code, so this cannot be brought back.", ErrorType.Conflict);

    public static Error TestLocked { get; } =
        new("TEST_LOCKED", "This test is open or finished, so it can no longer be changed.", ErrorType.Conflict);

    /// <summary>The same code and detail shape as the React app's schedule check: details.test lists what is missing.</summary>
    public static Error TestNotReady(IReadOnlyList<string> problems) =>
        new("TEST_NOT_READY", "This test is not ready to schedule yet.", ErrorType.Validation,
            new Dictionary<string, string[]> { ["test"] = problems.ToArray() });

    public static Error SeriesNotFound { get; } =
        new("SERIES_NOT_FOUND", "We could not find this series. It may have been removed.", ErrorType.NotFound);

    public static Error PricingPlanNotFound { get; } =
        new("PRICING_PLAN_NOT_FOUND", "We could not find this card of the pricing page.", ErrorType.NotFound);

    public static Error PricingPlansFull { get; } =
        new("PRICING_PLANS_FULL", "The pricing page has as many cards as it can hold. Change one that is switched off instead.", ErrorType.Conflict);

    public static Error ExamPlanNotFound { get; } =
        new("EXAM_PLAN_NOT_FOUND", "We could not find this plan.", ErrorType.NotFound);

    public static Error ExamPlanLocked { get; } =
        new("EXAM_PLAN_LOCKED", "Students already have this plan, so the exams and series in it cannot change. Switch it off and make a new plan.", ErrorType.Conflict);

    public static Error StudentPlanNotFound { get; } =
        new("STUDENT_PLAN_NOT_FOUND", "This plan of the student is not active any more.", ErrorType.NotFound);

    public static Error CouponInvalid(string message) =>
        new("COUPON_INVALID", message, ErrorType.Validation, new Dictionary<string, string[]> { ["coupon"] = [message] });

    public static Error SubscriptionNotFound { get; } =
        new("SUBSCRIPTION_NOT_FOUND", "This student does not have this series.", ErrorType.NotFound);

    public static Error StudentNotFound { get; } =
        new("STUDENT_NOT_FOUND", "We could not find this student.", ErrorType.NotFound);

    // Attempts
    public static Error NotOpen { get; } =
        new("NOT_OPEN", "This test has not opened yet.", ErrorType.Forbidden);

    public static Error TestClosed { get; } =
        new("TEST_CLOSED", "The window for this test has closed, so a new attempt cannot start.", ErrorType.Forbidden);

    public static Error NotEntitled { get; } =
        new("NOT_ENTITLED", "This test is part of a series you have not joined.", ErrorType.Forbidden);

    public static Error AlreadySubmitted { get; } =
        new("ALREADY_SUBMITTED", "You have already taken this test as many times as it allows.", ErrorType.Conflict);

    public static Error TestEmpty { get; } =
        new("TEST_EMPTY", "This test has no questions yet.", ErrorType.Conflict);

    public static Error AttemptNotFound { get; } =
        new("ATTEMPT_NOT_FOUND", "We could not find this attempt.", ErrorType.NotFound);

    public static Error AttemptSubmitted { get; } =
        new("ATTEMPT_SUBMITTED", "This attempt has been submitted. Open the result instead.", ErrorType.Conflict);

    public static Error AttemptEnded { get; } =
        new("ATTEMPT_ENDED", "The time for this test is over. Your answers were submitted.", ErrorType.Conflict);

    // Results
    public static Error ResultNotFound { get; } =
        new("RESULT_NOT_FOUND", "We could not find this result.", ErrorType.NotFound);

    public static Error NotSubmitted { get; } =
        new("NOT_SUBMITTED", "This attempt is still running. The result is there once it is submitted.", ErrorType.Conflict);

    public static Error ResultNotPublished { get; } =
        new("RESULT_NOT_PUBLISHED", "The institute has not released the results of this test yet.", ErrorType.Forbidden);

    public static Error AnswersHidden { get; } =
        new("ANSWERS_HIDDEN", "This test does not show the answers.", ErrorType.Forbidden);

    public static Error QuestionNotInAttempt { get; } =
        new("QUESTION_NOT_IN_ATTEMPT", "That question is not part of this attempt.", ErrorType.NotFound);

    public static Error NoCity { get; } =
        new("NO_CITY", "Add your city to your profile to see the leaderboard of your city.", ErrorType.Conflict);

    public static Error NoBatch { get; } =
        new("NO_BATCH", "You are not in a batch, so there is no batch leaderboard.", ErrorType.Conflict);

    public static Error BatchNotFound { get; } =
        new("BATCH_NOT_FOUND", "We could not find this batch.", ErrorType.NotFound);

    public static Error TestNotFinished { get; } =
        new("TEST_NOT_FINISHED", "This test has not ended yet, so there is nothing to analyse.", ErrorType.Conflict);

    public static Error IssueNotFound { get; } =
        new("ISSUE_NOT_FOUND", "We could not find this report.", ErrorType.NotFound);

    public static Error BookmarkNotFound { get; } =
        new("BOOKMARK_NOT_FOUND", "We could not find this saved question.", ErrorType.NotFound);

    // Correcting an answer key
    public static Error KeyInvalid(string message) =>
        new("KEY_INVALID", message, ErrorType.Validation, new Dictionary<string, string[]> { ["correctKeys"] = [message] });

    public static Error KeyUnchanged { get; } =
        new("KEY_UNCHANGED", "This is already the answer of the question. Nothing was changed.", ErrorType.Conflict);

    public static Error QuestionNotLocked { get; } =
        new("QUESTION_NOT_LOCKED", "No student has answered this question yet, so you can change its answer in the question editor.", ErrorType.Conflict);

    public static Error StatusUnsupported { get; } =
        new("STATUS_UNSUPPORTED", "Only status=completed is supported here.", ErrorType.BadRequest);

    public static Error TestNotEnded { get; } =
        new("TEST_NOT_ENDED", "Results can be released only after the test has ended.", ErrorType.Conflict);

    // Batches and students
    public static Error BatchFull { get; } =
        new("BATCH_FULL", "This batch has no free seats. Make the batch bigger or choose another one.", ErrorType.Conflict);

    public static Error BatchNameTaken =>
        ValidationField("name", "A batch with this name already exists.");

    // Leads and follow-ups
    public static Error LeadNotFound { get; } =
        new("LEAD_NOT_FOUND", "We could not find this lead.", ErrorType.NotFound);

    public static Error AlreadyAdmitted { get; } =
        new("ALREADY_ADMITTED", "This student has joined. Their fees are on the Fees screen.", ErrorType.Conflict);

    public static Error LeadPhoneTaken(string otherName) =>
        ValidationField("phone", $"A lead with this number already exists: {otherName}.");

    public static Error LeadNeedsEmail { get; } =
        new("LEAD_NEEDS_EMAIL", "Add the Gmail address of the student to the lead first. They sign in with it.", ErrorType.Conflict);

    public static Error LeadEmailTaken { get; } =
        new("LEAD_EMAIL_TAKEN", "This Gmail address already belongs to someone at another institute or to a staff member.", ErrorType.Conflict);

    public static Error StudentHasFeePlan { get; } =
        new("FEE_PLAN_EXISTS", "This student already has a fee plan. Open it on the Fees screen.", ErrorType.Conflict);

    public static Error QuoteDoesNotAddUp { get; } =
        new("QUOTE_INVALID", "The fee quote cannot be turned into a payment plan. Check the fee, the scholarship and the payments.", ErrorType.Conflict);

    public static Error FollowUpNotFound { get; } =
        new("FOLLOW_UP_NOT_FOUND", "We could not find this follow-up.", ErrorType.NotFound);

    public static Error LeadClosed { get; } =
        new("LEAD_CLOSED", "This lead has joined or been lost, so there is nothing to follow up.", ErrorType.Conflict);

    // Fees, payments and receipts
    public static Error FeePlanNotFound { get; } =
        new("FEE_PLAN_NOT_FOUND", "This student has no fee plan.", ErrorType.NotFound);

    public static Error PaymentExceedsBalance(decimal balance) =>
        ValidationField("amount", $"This is more than the balance of ₹{balance:#,0.##}.");

    public static Error PaymentNotFound { get; } =
        new("PAYMENT_NOT_FOUND", "We could not find this payment.", ErrorType.NotFound);

    public static Error ReceiptNotFound { get; } =
        new("RECEIPT_NOT_FOUND", "We could not find this receipt.", ErrorType.NotFound);

    public static Error PaymentsNotEnabled { get; } =
        new("PAYMENTS_NOT_ENABLED", "Online payment is not available right now. Please contact us.", ErrorType.Conflict);

    public static Error PaymentSignatureInvalid { get; } =
        new("PAYMENT_SIGNATURE_INVALID", "We could not confirm this payment with Razorpay. If money was taken from your account, it will be matched automatically.", ErrorType.BadRequest);

    public static Error PaymentNotPending { get; } =
        new("PAYMENT_NOT_PENDING", "This payment is not waiting for money.", ErrorType.Conflict);

    public static Error PaymentNotRefundable { get; } =
        new("PAYMENT_NOT_REFUNDABLE", "Only a payment that was paid can be refunded.", ErrorType.Conflict);

    public static Error GatewayFailed(string message) =>
        new("PAYMENT_GATEWAY_ERROR", message, ErrorType.BadGateway);

    public static Error RazorpayKeysInvalid { get; } =
        new("RAZORPAY_KEYS_INVALID", "Online payment is not set up correctly on our side. No money was taken. Please contact us.", ErrorType.Validation,
            new Dictionary<string, string[]> { ["keySecret"] = ["Razorpay did not accept these keys."] });

    public static Error WebhookSignatureInvalid { get; } =
        new("WEBHOOK_SIGNATURE_INVALID", "The webhook signature is not valid.", ErrorType.Unauthorized);

    // WhatsApp messaging
    public static Error TemplateNotFound { get; } =
        new("TEMPLATE_NOT_FOUND", "We could not find this template.", ErrorType.NotFound);

    public static Error TemplateInReview { get; } =
        new("TEMPLATE_IN_REVIEW", "WhatsApp is still looking at this template. You can change it once WhatsApp has answered.", ErrorType.Conflict);

    public static Error TemplateNotApproved { get; } =
        new("TEMPLATE_NOT_APPROVED", "WhatsApp has not approved this template yet, so it cannot be sent.", ErrorType.Conflict);

    public static Error TemplateNameTaken =>
        ValidationField("name", "A template with this name already exists.");

    public static Error NoConsent { get; } =
        new("NO_CONSENT", "This person has not agreed to WhatsApp messages.", ErrorType.Conflict);

    public static Error NoPhone { get; } =
        new("NO_PHONE", "This person has no mobile number we can send to.", ErrorType.Conflict);

    public static Error NothingDue { get; } =
        new("NOTHING_DUE", "This student has no fee left to pay.", ErrorType.Conflict);

    /// <summary>The template needs details the person does not have, for example a batch before they have joined one.</summary>
    public static Error MessageDetailsMissing(IReadOnlyList<string> missing) =>
        new("DETAILS_MISSING", $"This message needs {string.Join(" and ", missing.Select(name => $"[{name}]"))}, which this person does not have yet.",
            ErrorType.Conflict, new Dictionary<string, string[]> { ["template"] = missing.ToArray() });

    public static Error WhatsAppFailed(string message) =>
        new("WHATSAPP_PROVIDER_ERROR", message, ErrorType.BadGateway);

    public static Error CampaignNotFound { get; } =
        new("CAMPAIGN_NOT_FOUND", "We could not find this campaign.", ErrorType.NotFound);

    public static Error CampaignNotDraft { get; } =
        new("CAMPAIGN_NOT_DRAFT", "Only a saved draft can be sent from here.", ErrorType.Conflict);

    public static Error CampaignAlreadySent { get; } =
        new("CAMPAIGN_ALREADY_SENT", "This campaign has already gone out, so it cannot be cancelled.", ErrorType.Conflict);

    // Sheet imports of students and leads
    public static Error ImportEmailTaken { get; } =
        new("IMPORT_EMAIL_TAKEN", "One of the Gmail addresses already has an account since the sheet was checked. Upload the sheet again.", ErrorType.Conflict);

    public static Error ImportPhoneTaken { get; } =
        new("IMPORT_PHONE_TAKEN", "One of the phone numbers became a lead since the sheet was checked. Upload the sheet again.", ErrorType.Conflict);

    // Reports and documents (Module 8)
    public static Error ReportNotFound { get; } =
        new("REPORT_NOT_FOUND", "We could not find this report.", ErrorType.NotFound);

    public static Error ReportTooLarge(int limit) =>
        new("REPORT_TOO_LARGE", $"This report has more than {limit:N0} rows. Choose fewer days or a single batch and try again.", ErrorType.BadRequest);
}
