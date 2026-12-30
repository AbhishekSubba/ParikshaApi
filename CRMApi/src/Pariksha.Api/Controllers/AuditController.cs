using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>Who did what. Only an Admin or the SuperAdmin may read it.</summary>
[Route("api/v1/admin/audit")]
[Authorize(Roles = Roles.AdminList)]
public sealed class AdminAuditController : ApiControllerBase
{
    private readonly IAuditService _audit;

    public AdminAuditController(IAuditService audit)
    {
        _audit = audit;
    }

    /// <summary>The audit log, newest first. Filter by person, action, record and day.</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] AuditQuery query, CancellationToken cancellationToken) =>
        Respond(await _audit.ListAsync(query, cancellationToken));
}
