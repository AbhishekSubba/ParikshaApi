using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>A teacher's own subjects. A teacher makes tests of these only, and none at all until they are chosen.</summary>
[Route("api/v1/crm/staff/{id:guid}/subjects")]
[Authorize(Policy = Permissions.ManageStaff)]
public sealed class StaffSubjectsController : ApiControllerBase
{
    private readonly ITeacherSubjectService _teacherSubjects;

    public StaffSubjectsController(ITeacherSubjectService teacherSubjects)
    {
        _teacherSubjects = teacherSubjects;
    }

    [HttpGet]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await _teacherSubjects.GetAsync(id, cancellationToken));

    /// <summary>Replaces the list. Send an empty list to clear it.</summary>
    [HttpPut]
    public async Task<IActionResult> Set(Guid id, [FromBody] SetTeacherSubjectsRequest request, CancellationToken cancellationToken) =>
        Respond(await _teacherSubjects.SetAsync(id, request, cancellationToken));
}
