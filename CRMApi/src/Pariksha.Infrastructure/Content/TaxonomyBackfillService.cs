using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Content;

/// <summary>
/// Gives an institute that was created before the question bank existed its starting subjects and topics.
/// New institutes get them when they are created. Runs after the database check, and does nothing when there is
/// nothing to do, so starting the API many times changes nothing after the first.
/// </summary>
public sealed class TaxonomyBackfillService : IHostedService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<TaxonomyBackfillService> _logger;

    public TaxonomyBackfillService(
        IServiceScopeFactory scopes,
        ILogger<TaxonomyBackfillService> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ITaxonomyRepository>().BackfillAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A missing starting list is not worth stopping the API for. An admin can add subjects by hand.
            _logger.LogError(exception, "Giving institutes their starting subjects failed. The API keeps starting.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
