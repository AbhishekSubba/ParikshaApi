using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>The students table. The same routes as the React app's adminPeople.api.ts.</summary>
[Route("api/v1/admin/students")]
public sealed class AdminStudentsController : ApiControllerBase
{
    private readonly IStudentAdminService _students;

    public AdminStudentsController(IStudentAdminService students)
    {
        _students = students;
    }

    /// <summary>A page of students with the filters of the screen.</summary>
    [HttpGet]
    [Authorize(Policy = Permissions.ViewStudents)]
    public async Task<IActionResult> List([FromQuery] StudentQuery query, CancellationToken cancellationToken) =>
        Respond(await _students.ListAsync(query, cancellationToken));

    /// <summary>Every student that matches the filters, as CSV. Not only the page on screen.</summary>
    [HttpGet("export")]
    [Authorize(Policy = Permissions.ViewStudents)]
    public async Task<IActionResult> Export([FromQuery] StudentQuery query, CancellationToken cancellationToken) =>
        RespondCsv(await _students.ExportAsync(query, cancellationToken), "students.csv");

    /// <summary>Adds one student. They sign in with the Gmail address given here. Only the institute admin.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.InstituteAdmin)]
    public async Task<IActionResult> Add([FromBody] AddStudentRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _students.AddAsync(request, cancellationToken), student => $"/api/v1/admin/students/{student.Id}");
}
