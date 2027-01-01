using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Imports;
using Pariksha.Application.Mapping;
using Pariksha.Application.Services;

namespace Pariksha.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        MappingConfig.Register();

        // Every validator in this assembly, found by scanning.
        services.AddValidatorsFromAssemblyContaining<IAuthService>(includeInternalTypes: false);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IGuestService, GuestService>();
        services.AddScoped<IPlatformAdminService, PlatformAdminService>();
        services.AddScoped<ITeacherApplicationService, TeacherApplicationService>();
        services.AddScoped<IInstituteService, InstituteService>();
        services.AddScoped<IStaffService, StaffService>();

        // Module 2: the question bank and imports.
        services.AddScoped<ISubjectAccess, SubjectAccess>();
        services.AddScoped<ITaxonomyService, TaxonomyService>();
        services.AddScoped<IQuestionService, QuestionService>();
        services.AddScoped<ITeacherSubjectService, TeacherSubjectService>();
        services.AddScoped<IImportService, ImportService>();
        services.AddScoped<QuestionSheetChecker>();

        // One handler for each kind of sheet.
        services.AddScoped<IImportHandler, QuestionImportHandler>();
        services.AddScoped<IImportHandler, StudentImportHandler>();
        services.AddScoped<IImportHandler, LeadImportHandler>();

        // Module 3: tests, series, pricing and access.
        services.AddScoped<ISeriesService, SeriesService>();
        services.AddScoped<IPricingPlanService, PricingPlanService>();
        services.AddScoped<IExamPlanService, ExamPlanService>();
        services.AddScoped<ITestService, TestService>();
        services.AddScoped<ITestAccessService, TestAccessService>();

        // Module 4: attempts. Handlers of IAttemptSubmittedHandler are added here by the modules that need to react to a submit.
        services.AddScoped<AttemptSubmissionNotifier>();
        services.AddScoped<IAttemptAutoSubmitter, AttemptAutoSubmitter>();
        services.AddScoped<IAttemptService, AttemptService>();

        // Module 5: results, the student home, the admin dashboard and analytics, and corrections.
        // A submit is scored by this handler. The notifier and the rescore scheduler have do-nothing defaults here; the
        // Infrastructure and Api layers replace them with the real ones (SignalR, Hangfire) when those are switched on.
        services.AddScoped<IAttemptSubmittedHandler, ScoringHandler>();
        services.AddScoped<IScoringService, ScoringService>();
        services.AddScoped<IResultService, ResultService>();
        services.AddScoped<IStudentHomeService, StudentHomeService>();
        services.AddScoped<IInsightsService, InsightsService>();
        services.AddScoped<IKeyCorrectionService, KeyCorrectionService>();
        services.AddScoped<IQuestionIssueService, QuestionIssueService>();
        services.TryAddSingleton<IResultsNotifier, NullResultsNotifier>();
        services.TryAddSingleton<IRescoreScheduler, NoopRescoreScheduler>();

        // Module 6: batches, students, leads, follow-ups, fees, online payments and receipts.
        services.AddScoped<IBatchService, BatchService>();
        services.AddScoped<IStudentAdminService, StudentAdminService>();
        services.AddScoped<ILeadService, LeadService>();
        services.AddScoped<IFollowUpService, FollowUpService>();
        services.AddScoped<IFeeService, FeeService>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IAccountingService, AccountingService>();
        services.AddScoped<IPaymentSettingsService, PaymentSettingsService>();

        // Module 7: WhatsApp templates, campaigns, one-off messages, the background worker and the provider's reports. The scheduler and
        // the settings have defaults here; Infrastructure replaces them with Hangfire and the configured values.
        services.AddScoped<IWhatsAppService, WhatsAppService>();
        services.AddScoped<IMessageSender, MessageSender>();
        services.AddScoped<IMessagingWorker, MessagingWorker>();
        services.AddScoped<IWhatsAppWebhookService, WhatsAppWebhookService>();
        services.TryAddSingleton<IMessagingScheduler, NoopMessagingScheduler>();
        services.TryAddSingleton(_ => MessagingSettings.Default);

        // Module 8: the audit log (written by an API filter, read by the admins).
        services.AddScoped<IAuditService, AuditService>();

        // Module 8: Excel reports and PDF receipts.
        services.AddScoped<IReportService, ReportService>();

        return services;
    }
}
