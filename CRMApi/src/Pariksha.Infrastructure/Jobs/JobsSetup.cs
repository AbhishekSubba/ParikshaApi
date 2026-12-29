using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;
using Pariksha.Infrastructure.Persistence;

namespace Pariksha.Infrastructure.Jobs;

public static class JobsSetup
{
    /// <summary>The PostgreSQL schema that holds Hangfire's own tables. The app role owns it, so Hangfire creates them itself.</summary>
    public const string Schema = "hangfire";

    public static IServiceCollection AddBackgroundJobs(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(HangfireOptions.SectionName).Get<HangfireOptions>() ?? new HangfireOptions();
        if (!options.Enabled)
        {
            // Nothing runs the scheduled jobs, so nothing is scheduled either.
            services.AddSingleton<IAttemptScheduler, NoopAttemptScheduler>();
            // IMessagingScheduler needs no line here: the Application layer already registers the Noop one.
            return services;
        }

        var connectionString = configuration.GetSection(DatabaseOptions.SectionName).GetValue<string>(nameof(DatabaseOptions.ConnectionString)) ?? string.Empty;

        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(
                storage => storage.UseNpgsqlConnection(connectionString),
                new PostgreSqlStorageOptions { SchemaName = Schema, PrepareSchemaIfNecessary = true }));

        services.AddHangfireServer(server =>
        {
            server.WorkerCount = Math.Clamp(options.WorkerCount, 1, 32);
            server.ServerName = $"pariksha-{Environment.MachineName}";
        });

        services.AddScoped<TestStatusJob>();
        services.AddScoped<SubscriptionExpiryJob>();
        services.AddScoped<AttemptAutoSubmitJob>();
        services.AddScoped<AttemptSweepJob>();
        services.AddSingleton<IAttemptScheduler, HangfireAttemptScheduler>();

        // Module 5. The Noop rescore scheduler in the Application layer is replaced: a correction is now scored again
        // in the background, not inside the request.
        services.AddScoped<ResultsSweepJob>();
        services.AddScoped<RescoreJob>();
        services.AddSingleton<IRescoreScheduler, HangfireRescoreScheduler>();

        // Module 6: online payments that nobody finished are closed once an hour.
        services.AddScoped<PaymentsAbandonJob>();

        // Module 7: WhatsApp. The Noop scheduler of the Application layer is replaced, so "send now" starts the campaign at once.
        services.AddScoped<MessagingDispatchJob>();
        services.AddScoped<MessagingCampaignsJob>();
        services.AddScoped<MessagingTemplatesJob>();
        services.AddScoped<MessagingCleanupJob>();
        services.AddScoped<StartCampaignJob>();
        services.AddSingleton<IMessagingScheduler, HangfireMessagingScheduler>();

        // Module 8: old rows of the audit log are deleted once a night.
        services.AddScoped<AuditCleanupJob>();

        // Registered after the database check, so the database is ready when the schedule is saved.
        services.AddHostedService<RecurringJobsRegistrar>();

        return services;
    }
}

/// <summary>Saves the recurring schedule each time the API starts. Saving the same id again only updates it.</summary>
public sealed class RecurringJobsRegistrar : IHostedService
{
    public const string TestStatusId = "tests-sync-status";
    public const string SubscriptionExpiryId = "subscriptions-expire";
    public const string AttemptSweepId = "attempts-sweep";
    public const string ResultsSweepId = "results-sweep";
    public const string PaymentsAbandonId = "payments-abandon";
    public const string MessagingDispatchId = "messaging-dispatch";
    public const string MessagingCampaignsId = "messaging-campaigns";
    public const string MessagingTemplatesId = "messaging-templates";
    public const string MessagingCleanupId = "messaging-cleanup";
    public const string AuditCleanupId = "audit-cleanup";

    private readonly IRecurringJobManager _jobs;
    private readonly ILogger<RecurringJobsRegistrar> _logger;

    public RecurringJobsRegistrar(IRecurringJobManager jobs, ILogger<RecurringJobsRegistrar> logger)
    {
        _jobs = jobs;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var options = new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc };

        _jobs.AddOrUpdate<TestStatusJob>(TestStatusId, job => job.RunAsync(CancellationToken.None), Cron.Minutely(), options);
        _jobs.AddOrUpdate<SubscriptionExpiryJob>(SubscriptionExpiryId, job => job.RunAsync(CancellationToken.None), Cron.Hourly(), options);
        _jobs.AddOrUpdate<AttemptSweepJob>(AttemptSweepId, job => job.RunAsync(CancellationToken.None), Cron.Minutely(), options);
        _jobs.AddOrUpdate<ResultsSweepJob>(ResultsSweepId, job => job.RunAsync(CancellationToken.None), "*/5 * * * *", options);
        _jobs.AddOrUpdate<PaymentsAbandonJob>(PaymentsAbandonId, job => job.RunAsync(CancellationToken.None), Cron.Hourly(), options);
        _jobs.AddOrUpdate<MessagingDispatchJob>(MessagingDispatchId, job => job.RunAsync(CancellationToken.None), Cron.Minutely(), options);
        _jobs.AddOrUpdate<MessagingCampaignsJob>(MessagingCampaignsId, job => job.RunAsync(CancellationToken.None), Cron.Minutely(), options);
        _jobs.AddOrUpdate<MessagingTemplatesJob>(MessagingTemplatesId, job => job.RunAsync(CancellationToken.None), Cron.Minutely(), options);
        _jobs.AddOrUpdate<MessagingCleanupJob>(MessagingCleanupId, job => job.RunAsync(CancellationToken.None), "*/5 * * * *", options);

        // 22:00 UTC is 3:30 in the morning in India, when nobody is working.
        _jobs.AddOrUpdate<AuditCleanupJob>(AuditCleanupId, job => job.RunAsync(CancellationToken.None), "0 22 * * *", options);

        _logger.LogInformation(
            "Recurring jobs saved: {Test}, {Subscription}, {Attempts}, {Results}, {Payments}, {Dispatch}, {Campaigns}, {Templates}, {Cleanup}, {Audit}.",
            TestStatusId,
            SubscriptionExpiryId,
            AttemptSweepId,
            ResultsSweepId,
            PaymentsAbandonId,
            MessagingDispatchId,
            MessagingCampaignsId,
            MessagingTemplatesId,
            MessagingCleanupId,
            AuditCleanupId);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
