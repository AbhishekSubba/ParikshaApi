using Microsoft.Extensions.Logging;
using Pariksha.Application.Abstractions;

namespace Pariksha.Infrastructure.Jobs;

/// <summary>
/// Saves the statuses that time brings: a scheduled test goes live when its time comes, and a live test closes when its
/// window ends. Students and admins already see the right status without this job, because the database works it out on
/// every read. The job keeps the stored column true, so lists that filter by it and the reports stay right too.
/// Running it twice in a row changes nothing the second time.
/// </summary>
public sealed class TestStatusJob
{
    private readonly ITestRepository _tests;
    private readonly ILogger<TestStatusJob> _logger;

    public TestStatusJob(ITestRepository tests, ILogger<TestStatusJob> logger)
    {
        _tests = tests;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var changes = await _tests.SyncStatusAsync(cancellationToken);
        if (changes.Count > 0)
        {
            _logger.LogInformation(
                "Test statuses updated: {Live} went live, {Closed} closed.",
                changes.Count(change => change.NewStatus == "live"),
                changes.Count(change => change.NewStatus == "closed"));
        }
    }
}
