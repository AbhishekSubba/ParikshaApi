using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Pariksha.Application.Abstractions;
using Pariksha.Infrastructure.Auditing;
using Pariksha.Infrastructure.Auth;
using Pariksha.Infrastructure.Caching;
using Pariksha.Infrastructure.Common;
using Pariksha.Infrastructure.Content;
using Pariksha.Infrastructure.Jobs;
using Pariksha.Infrastructure.Payments;
using Pariksha.Infrastructure.Persistence;
using Pariksha.Infrastructure.Persistence.Repositories;
using Pariksha.Infrastructure.Reports;
using Pariksha.Infrastructure.Seeding;
using Pariksha.Infrastructure.WhatsApp;

namespace Pariksha.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        DapperSetup.Configure();

        // Options are checked when the API starts, so a missing secret stops it with a clear message
        // instead of failing on the first request.
        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ConnectionString),
                "Database:ConnectionString is not set. Set it with the environment variable Database__ConnectionString or with dotnet user-secrets.")
            .ValidateOnStart();

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(
                options => Encoding.UTF8.GetByteCount(options.SigningKey) >= JwtOptions.MinimumKeyLength,
                $"Jwt:SigningKey must be at least {JwtOptions.MinimumKeyLength} characters. Set it with the environment variable Jwt__SigningKey or with dotnet user-secrets.")
            .Validate(options => options.AccessTokenMinutes is > 0 and <= 120, "Jwt:AccessTokenMinutes must be between 1 and 120.")
            .Validate(options => options.RefreshTokenDays is > 0 and <= 365, "Jwt:RefreshTokenDays must be between 1 and 365.")
            .ValidateOnStart();

        services.AddOptions<GoogleOptions>().Bind(configuration.GetSection(GoogleOptions.SectionName));
        services.AddOptions<SeedOptions>().Bind(configuration.GetSection(SeedOptions.SectionName));

        services.AddSingleton(provider => NpgsqlDataSource.Create(provider.GetRequiredService<IOptions<DatabaseOptions>>().Value.ConnectionString));
        services.AddSingleton<IDbExecutor, DbExecutor>();

        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<IAccountRepository, AccountRepository>();
        services.AddScoped<IStaffRepository, StaffRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IGuestRepository, GuestRepository>();
        services.AddScoped<IPlatformAdminRepository, PlatformAdminRepository>();
        services.AddScoped<ITeacherApplicationRepository, TeacherApplicationRepository>();

        // Module 2: the question bank and imports.
        services.AddScoped<ITaxonomyRepository, TaxonomyRepository>();
        services.AddScoped<IQuestionRepository, QuestionRepository>();
        services.AddScoped<ITeacherSubjectRepository, TeacherSubjectRepository>();
        services.AddScoped<IImportRepository, ImportRepository>();
        services.AddSingleton<ISheetReader, SheetReader>();
        services.AddSingleton<IWorkbookWriter, WorkbookWriter>();
        // One sanitizer for each request: its settings are not meant to be shared between threads.
        services.AddScoped<IRichTextSanitizer, RichTextSanitizer>();

        // Module 3: series, tests, pricing and access.
        services.AddScoped<ISeriesRepository, SeriesRepository>();
        services.AddScoped<IPricingPlanRepository, PricingPlanRepository>();
        services.AddScoped<IExamPlanRepository, ExamPlanRepository>();
        services.AddScoped<ITestRepository, TestRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();

        // Module 4: attempts.
        services.AddScoped<IAttemptRepository, AttemptRepository>();

        // Module 5: results, the student home, the admin dashboard and analytics.
        services.AddScoped<IResultRepository, ResultRepository>();
        services.AddScoped<IStudentHomeRepository, StudentHomeRepository>();
        services.AddScoped<IInsightsRepository, InsightsRepository>();
        services.AddResultsCache(configuration);

        // Module 6: batches, leads, fees, and online payments through each institute's own Razorpay account.
        services.AddScoped<IBatchRepository, BatchRepository>();
        services.AddScoped<IStudentAdminRepository, StudentAdminRepository>();
        services.AddScoped<ILeadRepository, LeadRepository>();
        services.AddScoped<IFeeRepository, FeeRepository>();
        services.AddScoped<IPaymentRepository, PaymentRepository>();

        // The key that encrypts the institutes' Razorpay secrets is checked when it is first used, not at start, so the API runs
        // without it for people who do not use online payments.
        services.AddOptions<PaymentsOptions>().Bind(configuration.GetSection(PaymentsOptions.SectionName));
        services.AddSingleton<ISecretProtector, AesGcmSecretProtector>();
        services.AddSingleton<IWebhookUrls, WebhookUrls>();
        services.AddHttpClient<IRazorpayGateway, RazorpayGateway>((provider, client) =>
        {
            var baseUrl = provider.GetRequiredService<IOptions<PaymentsOptions>>().Value.RazorpayApiUrl;
            client.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/");
            client.Timeout = TimeSpan.FromSeconds(20);
        });

        // Module 7: WhatsApp templates, campaigns and reminders. The provider that ships only logs messages; a real one is another
        // IWhatsAppProvider that takes its place here. Hangfire (when switched on) sends the queue and starts the campaigns.
        services.AddScoped<IMessagingRepository, MessagingRepository>();
        services.AddOptions<WhatsAppOptions>()
            .Bind(configuration.GetSection(WhatsAppOptions.SectionName))
            .Validate(
                options => string.Equals(options.Provider, WhatsAppOptions.FakeProvider, StringComparison.OrdinalIgnoreCase),
                $"WhatsApp:Provider must be \"{WhatsAppOptions.FakeProvider}\": it is the only provider built in.")
            .Validate(
                options => options.BatchSize is >= 1 and <= 500
                    && options.MaxMessagesPerRun is >= 1 and <= 10_000
                    && options.Concurrency is >= 1 and <= 32
                    && options.MaxAttempts is >= 1 and <= 10
                    && options.StaleMinutes is >= 1 and <= 1_440
                    && options.Fake.ApprovalSeconds is >= 0 and <= 86_400,
                "WhatsApp settings are out of range: BatchSize 1-500, MaxMessagesPerRun 1-10000, Concurrency 1-32, MaxAttempts 1-10, StaleMinutes 1-1440, Fake:ApprovalSeconds 0-86400.")
            .ValidateOnStart();
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<WhatsAppOptions>>().Value.ToSettings());
        services.AddSingleton<IWhatsAppProvider, FakeWhatsAppProvider>();

        // Module 8: the audit log. Rows older than Audit:RetentionDays are deleted by a nightly job (when Hangfire is on).
        services.AddScoped<IAuditRepository, AuditRepository>();
        services.AddScoped<IDemoDataRepository, DemoDataRepository>();
        services.AddOptions<AuditOptions>()
            .Bind(configuration.GetSection(AuditOptions.SectionName))
            .Validate(
                options => options.IsValid,
                $"Audit:RetentionDays must be 0 (keep everything) or at least {AuditOptions.MinimumRetentionDays}.")
            .ValidateOnStart();

        // PDF receipts and Excel reports. Both are stateless.
        services.AddSingleton<IReceiptPdfRenderer, ReceiptPdfRenderer>();
        services.AddSingleton<IReportWorkbook, ReportWorkbook>();

        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IGoogleTokenVerifier, GoogleTokenVerifier>();

        // Order matters: check that the database scripts were run, then seed. The API never changes the database itself.
        services.AddHostedService<DatabaseStartupCheck>();
        services.AddHostedService<SeedService>();
        services.AddHostedService<TaxonomyBackfillService>();
        services.AddHostedService<DemoQuestionSeedService>();
        services.AddHostedService<DemoDataSeedService>();

        // After the database check: Hangfire's recurring jobs need the database to be ready.
        services.AddBackgroundJobs(configuration);

        return services;
    }
}
