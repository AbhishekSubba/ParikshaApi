using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Infrastructure.Persistence;

namespace Pariksha.Api.Controllers;

[Route("api/v1/health")]
[AllowAnonymous]
public sealed class HealthController : ApiControllerBase
{
    private readonly IDbExecutor _db;
    private readonly ILogger<HealthController> _logger;

    public HealthController(IDbExecutor db, ILogger<HealthController> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <summary>Is the API up? Does not touch the database.</summary>
    [HttpGet]
    public IActionResult Live() => Ok(new { status = "ok", time = DateTimeOffset.UtcNow });

    /// <summary>Can the API reach its database?</summary>
    [HttpGet("ready")]
    public async Task<IActionResult> Ready(CancellationToken cancellationToken)
    {
        try
        {
            await _db.ScalarAsync<int>(DbScope.Platform, "fn_db_ping", null, cancellationToken);
            return Ok(new { status = "ready", time = DateTimeOffset.UtcNow });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "The readiness check could not reach the database.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { status = "database-unavailable", time = DateTimeOffset.UtcNow });
        }
    }
}
