using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>The platform's own details: its legal name, address and GST number, which are printed on receipts.</summary>
[Route("api/v1/platform/profile")]
public sealed class PlatformProfileController : ApiControllerBase
{
    private readonly IInstituteService _profile;

    public PlatformProfileController(IInstituteService profile)
    {
        _profile = profile;
    }

    [HttpGet]
    [Authorize(Roles = $"{Roles.AdminList},{Roles.Accounts}")]
    public async Task<IActionResult> Get(CancellationToken cancellationToken) =>
        Respond(await _profile.GetCurrentAsync(cancellationToken));

    [HttpPut]
    [Authorize(Roles = Roles.AdminList)]
    public async Task<IActionResult> Update([FromBody] UpdateInstituteRequest request, CancellationToken cancellationToken) =>
        Respond(await _profile.UpdateCurrentAsync(request, cancellationToken));
}
