using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>Everyone who works at the institute and can sign in. The same routes as the React app's crmStaff.api.ts.</summary>
[Route("api/v1/crm/staff")]
[Authorize(Policy = Permissions.ManageStaff)]
public sealed class StaffController : ApiControllerBase
{
    private readonly IStaffService _staff;

    public StaffController(IStaffService staff)
    {
        _staff = staff;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Respond(await _staff.ListAsync(cancellationToken));

    /// <summary>Lets a person sign in with their Google account, with a role.</summary>
    [HttpPost]
    public async Task<IActionResult> Invite([FromBody] InviteStaffRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _staff.InviteAsync(request, cancellationToken), member => $"/api/v1/crm/staff/{member.Id}");

    /// <summary>Changes a person's role and area. Takes effect the next time they sign in.</summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateStaffRequest request, CancellationToken cancellationToken) =>
        Respond(await _staff.UpdateAsync(id, request, cancellationToken));

    /// <summary>Takes away a person's access.</summary>
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Remove(Guid id, CancellationToken cancellationToken) =>
        RespondNoContent(await _staff.RemoveAsync(id, cancellationToken));
}
