using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pariksha.Application.Abstractions;
using Pariksha.Domain.Identity;

namespace Pariksha.Infrastructure.Seeding;

/// <summary>
/// Puts a few sample questions into the demo institute, once. It runs after the subjects and topics exist,
/// and only when demo data is on (never in Production). It does nothing when the institute already has
/// questions, so starting the API many times changes nothing after the first.
/// </summary>
public sealed class DemoQuestionSeedService : IHostedService
{
    private const string DemoSlug = "demo-institute";

    private readonly IServiceScopeFactory _scopes;
    private readonly SeedOptions _options;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<DemoQuestionSeedService> _logger;

    public DemoQuestionSeedService(
        IServiceScopeFactory scopes,
        IOptions<SeedOptions> options,
        IHostEnvironment environment,
        ILogger<DemoQuestionSeedService> logger)
    {
        _scopes = scopes;
        _options = options.Value;
        _environment = environment;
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
            // Sample questions are a convenience, so a problem here must not stop the API.
            _logger.LogWarning(exception, "Could not add the sample questions to the demo institute. The API keeps starting.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var tenant = await services.GetRequiredService<ITenantRepository>().GetBySlugAsync(DemoSlug, cancellationToken);
        if (tenant is null)
        {
            return;
        }

        var questions = services.GetRequiredService<IQuestionRepository>();
        if ((await questions.GetCountsAsync(tenant.Id, cancellationToken)).Total > 0)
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

        var taxonomy = services.GetRequiredService<ITaxonomyRepository>();
        var added = 0;
        foreach (var sample in DemoQuestions.All)
        {
            var found = await taxonomy.ResolveAsync(tenant.Id, sample.Family, sample.Subject, sample.Topic, cancellationToken);
            if (found?.TopicId is not { } topicId)
            {
                continue;
            }

            var write = sample.Write with { SubjectId = found.SubjectId, TopicId = topicId };
            var created = await questions.CreateAsync(
                tenant.Id, admin.Id, Guid.CreateVersion7(), write, Guid.CreateVersion7(), copiedFromId: null, supersedesId: null, cancellationToken);
            if (created.IsSuccess)
            {
                added++;
            }
        }

        _logger.LogInformation("Added {Count} sample questions to the demo institute '{Slug}'.", added, DemoSlug);
    }
}
