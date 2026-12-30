using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>The SuperAdmin's screens: the numbers of the whole platform, and deleting and bringing back anything in it.</summary>
[Route("api/v1/platform")]
[Authorize(Roles = Roles.SuperAdmin)]
public sealed class PlatformController : ApiControllerBase
{
    private readonly IPlatformAdminService _platform;

    public PlatformController(IPlatformAdminService platform)
    {
        _platform = platform;
    }

    [HttpGet("overview")]
    public async Task<IActionResult> Overview(CancellationToken cancellationToken) =>
        Respond(await _platform.GetOverviewAsync(cancellationToken));

    /// <summary>One page of a kind: people, tests, series, questions, batches, leads or coupons. ?deleted=true lists what was deleted.</summary>
    [HttpGet("items/{kind}")]
    public async Task<IActionResult> List(string kind, [FromQuery] PlatformItemsQuery query, CancellationToken cancellationToken) =>
        Respond(await _platform.ListAsync(kind, query, cancellationToken));

    /// <summary>Deletes without erasing. 404 ITEM_NOT_FOUND, 409 ITEM_PROTECTED for a super admin.</summary>
    [HttpDelete("items/{kind}/{id:guid}")]
    public async Task<IActionResult> Delete(string kind, Guid id, CancellationToken cancellationToken) =>
        RespondNoContent(await _platform.DeleteAsync(kind, id, cancellationToken));

    /// <summary>Brings something back. 404 ITEM_NOT_FOUND, 409 RESTORE_CONFLICT.</summary>
    [HttpPost("items/{kind}/{id:guid}/restore")]
    public async Task<IActionResult> Restore(string kind, Guid id, CancellationToken cancellationToken) =>
        RespondNoContent(await _platform.RestoreAsync(kind, id, cancellationToken));
}
