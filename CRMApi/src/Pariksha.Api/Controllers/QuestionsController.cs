using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>The question bank. The same routes as the React app's adminQuestions.api.ts.</summary>
[Route("api/v1/admin/questions")]
[Authorize(Policy = Permissions.EditQuestions)]
public sealed class QuestionsController : ApiControllerBase
{
    private readonly IQuestionService _questions;

    public QuestionsController(IQuestionService questions)
    {
        _questions = questions;
    }

    /// <summary>One page of the bank, with counts for the whole bank. Filters are optional.</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] QuestionQuery query, CancellationToken cancellationToken) =>
        Respond(await _questions.ListAsync(query, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await _questions.GetAsync(id, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveQuestionRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _questions.CreateAsync(request, cancellationToken), question => $"/api/v1/admin/questions/{question.Id}");

    /// <summary>
    /// Saves changes. If students have attempted a test that uses this question and the change would alter how
    /// it is marked, the response is a new question (a new id) with <c>replaces</c> set to the old one, which is archived.
    /// </summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveQuestionRequest request, CancellationToken cancellationToken) =>
        Respond(await _questions.UpdateAsync(id, request, cancellationToken));

    /// <summary>Archives, duplicates or moves up to 500 questions at once.</summary>
    [HttpPost("bulk")]
    public async Task<IActionResult> Bulk([FromBody] BulkQuestionRequest request, CancellationToken cancellationToken) =>
        Respond(await _questions.BulkAsync(request, cancellationToken));
}
