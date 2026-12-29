using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

[Route("api/v1/institute")]
public sealed class InstituteController : ApiControllerBase
{
    private readonly IInstituteService _institutes;

    public InstituteController(IInstituteService institutes)
    {
        _institutes = institutes;
    }

    /// <summary>Name, logo and colour for the login page. Send X-Tenant: slug. No sign-in needed.</summary>
    [HttpGet("public")]
    [AllowAnonymous]
    public async Task<IActionResult> GetPublic(CancellationToken cancellationToken) =>
        Respond(await _institutes.GetPublicAsync(cancellationToken));

    /// <summary>The institute's full profile, including GST details.</summary>
    [HttpGet]
    [Authorize(Roles = $"{Roles.InstituteAdmin},{Roles.Accounts}")]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        Respond(await _institutes.GetCurrentAsync(cancellationToken));

    /// <summary>Edits the institute's own profile. Slug, plan and status are not editable here.</summary>
    [HttpPut]
    [Authorize(Roles = Roles.InstituteAdmin)]
    public async Task<IActionResult> Update([FromBody] UpdateInstituteRequest request, CancellationToken cancellationToken) =>
        Respond(await _institutes.UpdateCurrentAsync(request, cancellationToken));
}
