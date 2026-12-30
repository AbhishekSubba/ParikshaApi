using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pariksha.Application.Abstractions;
using Pariksha.Domain.Identity;

namespace Pariksha.Infrastructure.Seeding;

/// <summary>
/// Fills the platform with demo students, batches, fees, receipts, leads, test series and WhatsApp templates, once, so every screen
/// of the React app has something to show. It runs after the sample questions are added (so the demo test can use them), only when
/// demo data is on, and never in Production. A second start finds the batches and changes nothing.
/// </summary>
public sealed class DemoDataSeedService : IHostedService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly SeedOptions _options;
    private readonly IHostEnvironment _environment;
    private readonly IClock _clock;
    private readonly ILogger<DemoDataSeedService> _logger;

    public DemoDataSeedService(
        IServiceScopeFactory scopes,
        IOptions<SeedOptions> options,
        IHostEnvironment environment,
        IClock clock,
        ILogger<DemoDataSeedService> logger)
    {
        _scopes = scopes;
        _options = options.Value;
        _environment = environment;
        _clock = clock;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_options.DemoData || _environment.IsProduction())
        {
            return;
        }

        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            await SeedAsync(scope.ServiceProvider, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Demo data is a convenience, so a problem here must not stop the API.
            _logger.LogWarning(exception, "Could not add the demo data. The API keeps starting.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var tenant = await services.GetRequiredService<ITenantRepository>().GetPlatformAsync(cancellationToken);
        if (tenant is null)
        {
            return;
        }

        var adminEmail = string.IsNullOrWhiteSpace(_options.DemoAdminEmail) ? "demo.admin@example.com" : _options.DemoAdminEmail;
        if (!EmailNormalizer.TryNormalize(adminEmail, out _, out var adminKey))
        {
            return;
        }

        var admin = await services.GetRequiredService<IAccountRepository>().FindForLoginAsync(adminKey, null, cancellationToken);
        if (admin is null)
        {
            return;
        }

        var today = Pariksha.Domain.Crm.IndiaTime.Today(_clock.UtcNow);
        var result = await services.GetRequiredService<IDemoDataRepository>().SeedAsync(tenant.Id, admin.Id, today, cancellationToken);

        switch (result.Code)
        {
            case "ok":
                _logger.LogInformation(
                    "Added demo data: {Students} students, {Batches} batches, {Payments} payments, {Leads} leads, {Tests} test.",
                    result.Students, result.Batches, result.Payments, result.Leads, result.Tests);
                break;
            case "already_seeded":
                break;
            default:
                _logger.LogWarning("The demo data was not added: {Code}.", result.Code);
                break;
        }

        var papers = await services.GetRequiredService<IDemoDataRepository>().SeedPreviousYearAsync(tenant.Id, admin.Id, _clock.UtcNow, cancellationToken);
        if (papers > 0)
        {
            _logger.LogInformation("Added {Count} sample previous-year papers.", papers);
        }
    }
}
