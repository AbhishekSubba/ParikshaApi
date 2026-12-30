using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>Applying to teach: the side of an Admin or the SuperAdmin, on the staff page.</summary>
[Route("api/v1/crm/teacher-applications")]
[Authorize(Roles = Roles.AdminList)]
public sealed class TeacherApplicationsController : ApiControllerBase
{
    private readonly ITeacherApplicationService _applications;

    public TeacherApplicationsController(ITeacherApplicationService applications)
    {
        _applications = applications;
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, CancellationToken cancellationToken) =>
        Respond(await _applications.ListAsync(status, cancellationToken));

    /// <summary>
    /// The degree. The name starts with "Download", so the audit log writes down who opened it. It is sent as an attachment that no browser may
    /// guess the type of or keep a copy of.
    /// </summary>
    [HttpGet("{id:guid}/document")]
    public async Task<IActionResult> DownloadDocument(Guid id, CancellationToken cancellationToken)
    {
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return RespondFile(await _applications.GetDocumentAsync(id, cancellationToken));
    }

    /// <summary>Makes the person a teacher, with the subjects chosen. 409 APPLICATION_DECIDED when someone was quicker.</summary>
    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ApproveTeacherRequest request, CancellationToken cancellationToken) =>
        RespondNoContent(await _applications.ApproveAsync(id, request, cancellationToken));

    /// <summary>Turns the application down with a reason. The person is a student again and can apply once more.</summary>
    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, [FromBody] RejectTeacherRequest request, CancellationToken cancellationToken) =>
        RespondNoContent(await _applications.RejectAsync(id, request, cancellationToken));
}
