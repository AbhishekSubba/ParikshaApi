using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>Batches: the groups students study in. The same routes as the React app's adminPeople.api.ts.</summary>
[Route("api/v1/admin/batches")]
public sealed class AdminBatchesController : ApiControllerBase
{
    private readonly IBatchService _batches;

    public AdminBatchesController(IBatchService batches)
    {
        _batches = batches;
    }

    /// <summary>Every running batch with its seats, and the totals above the list.</summary>
    [HttpGet]
    [Authorize(Policy = Permissions.ViewStudents)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Respond(await _batches.ListAsync(cancellationToken));

    /// <summary>One batch with the series it gives and the students who joined last.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Permissions.ViewStudents)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await _batches.GetAsync(id, cancellationToken));

    /// <summary>Opens a batch. Only the institute admin.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.InstituteAdmin)]
    public async Task<IActionResult> Create([FromBody] CreateBatchRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _batches.CreateAsync(request, cancellationToken), batch => $"/api/v1/admin/batches/{batch.Id}");

    /// <summary>
    /// Puts students into the batch by their Gmail. All or nothing: when the batch has no room for them all, nobody is moved.
    /// A student moves from their old batch and gets the series of the new one. Only the institute admin.
    /// </summary>
    [HttpPost("{id:guid}/students")]
    [Authorize(Roles = Roles.InstituteAdmin)]
    public async Task<IActionResult> AddStudents(Guid id, [FromBody] AddStudentsToBatchRequest request, CancellationToken cancellationToken) =>
        Respond(await _batches.AddStudentsAsync(id, request, cancellationToken));
}
