using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>Who did what, in this institute. Only the institute's admin may read it.</summary>
[Route("api/v1/admin/audit")]
[Authorize(Roles = Roles.InstituteAdmin)]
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

/// <summary>What the platform owner did outside any institute: creating and changing institutes. Only the SuperAdmin.</summary>
[Route("api/v1/platform/audit")]
[Authorize(Roles = Roles.SuperAdmin)]
public sealed class PlatformAuditController : ApiControllerBase
{
    private readonly IAuditService _audit;

    public PlatformAuditController(IAuditService audit)
    {
        _audit = audit;
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] AuditQuery query, CancellationToken cancellationToken) =>
        Respond(await _audit.ListAsync(query, cancellationToken));
}
