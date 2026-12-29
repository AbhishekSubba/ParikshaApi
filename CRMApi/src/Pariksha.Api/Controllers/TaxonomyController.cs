using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>The exams, subjects and topics of the question bank.</summary>
[Route("api/v1/admin/taxonomy")]
[Authorize(Policy = Permissions.EditQuestions)]
public sealed class TaxonomyController : ApiControllerBase
{
    private readonly ITaxonomyService _taxonomy;

    public TaxonomyController(ITaxonomyService taxonomy)
    {
        _taxonomy = taxonomy;
    }

    /// <summary>Names only, for the filters and pickers. All five exams are listed.</summary>
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Respond(await _taxonomy.ListAsync(cancellationToken));

    /// <summary>The same list with ids, for the screen that adds, renames and removes.</summary>
    [HttpGet("manage")]
    public async Task<IActionResult> ListForManagement(CancellationToken cancellationToken) =>
        Respond(await _taxonomy.ListForManagementAsync(cancellationToken));

    [HttpPost("subjects")]
    public async Task<IActionResult> CreateSubject([FromBody] CreateSubjectRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _taxonomy.CreateSubjectAsync(request, cancellationToken), subject => $"/api/v1/admin/taxonomy/subjects/{subject.Id}");

    [HttpPut("subjects/{id:guid}")]
    public async Task<IActionResult> RenameSubject(Guid id, [FromBody] RenameRequest request, CancellationToken cancellationToken) =>
        RespondNoContent(await _taxonomy.RenameSubjectAsync(id, request, cancellationToken));

    /// <summary>Fails with TAXONOMY_IN_USE while questions still use the subject.</summary>
    [HttpDelete("subjects/{id:guid}")]
    public async Task<IActionResult> RemoveSubject(Guid id, CancellationToken cancellationToken) =>
        RespondNoContent(await _taxonomy.RemoveSubjectAsync(id, cancellationToken));

    [HttpPost("subjects/{subjectId:guid}/topics")]
    public async Task<IActionResult> CreateTopic(Guid subjectId, [FromBody] CreateTopicRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _taxonomy.CreateTopicAsync(subjectId, request, cancellationToken), topic => $"/api/v1/admin/taxonomy/topics/{topic.Id}");

    [HttpPut("topics/{id:guid}")]
    public async Task<IActionResult> RenameTopic(Guid id, [FromBody] RenameRequest request, CancellationToken cancellationToken) =>
        RespondNoContent(await _taxonomy.RenameTopicAsync(id, request, cancellationToken));

    /// <summary>Fails with TAXONOMY_IN_USE while questions still use the topic.</summary>
    [HttpDelete("topics/{id:guid}")]
    public async Task<IActionResult> RemoveTopic(Guid id, CancellationToken cancellationToken) =>
        RespondNoContent(await _taxonomy.RemoveTopicAsync(id, cancellationToken));
}
