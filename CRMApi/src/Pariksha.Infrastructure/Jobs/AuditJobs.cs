using Hangfire;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pariksha.Application.Services;
using Pariksha.Infrastructure.Auditing;

namespace Pariksha.Infrastructure.Jobs;

/// <summary>Once a night, deletes audit rows older than Audit:RetentionDays. Zero days keeps everything.</summary>
public sealed class AuditCleanupJob
{
    private readonly IAuditService _audit;
    private readonly AuditOptions _options;
    private readonly ILogger<AuditCleanupJob> _logger;

    public AuditCleanupJob(IAuditService audit, IOptions<AuditOptions> options, ILogger<AuditCleanupJob> logger)
    {
        _audit = audit;
        _options = options.Value;
        _logger = logger;
    }

    // Tomorrow night does the same work, so a failed run is not retried.
    [AutomaticRetry(Attempts = 0)]
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var deleted = await _audit.CleanupAsync(_options.RetentionDays, cancellationToken);
        if (deleted > 0)
        {
            _logger.LogInformation("Audit cleanup done: {Count} rows older than {Days} days deleted.", deleted, _options.RetentionDays);
        }
    }
}
