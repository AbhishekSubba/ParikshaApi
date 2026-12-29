using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>Platform work: all institutes. Only the SuperAdmin.</summary>
[Route("api/v1/platform/tenants")]
[Authorize(Roles = Roles.SuperAdmin)]
public sealed class PlatformTenantsController : ApiControllerBase
{
    private readonly ITenantService _tenants;

    public PlatformTenantsController(ITenantService tenants)
    {
        _tenants = tenants;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? search,
        [FromQuery] string? status,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20) =>
        Respond(await _tenants.ListAsync(search, status, page, pageSize, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await _tenants.GetAsync(id, cancellationToken));

    /// <summary>Creates an institute and invites its first admin by Google email.</summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTenantRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _tenants.CreateAsync(request, cancellationToken), institute => $"/api/v1/platform/tenants/{institute.Id}");

    /// <summary>Changes plan, status (trial, active, suspended) and trial end.</summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateTenantRequest request, CancellationToken cancellationToken) =>
        Respond(await _tenants.UpdateAsync(id, request, cancellationToken));
}
