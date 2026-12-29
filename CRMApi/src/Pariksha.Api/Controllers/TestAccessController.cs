using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>What a student sees before pressing Start.</summary>
[Route("api/v1/tests")]
[Authorize(Roles = Roles.Student)]
public sealed class TestAccessController : ApiControllerBase
{
    private readonly ITestAccessService _access;

    public TestAccessController(ITestAccessService access)
    {
        _access = access;
    }

    /// <summary>Whether the signed-in student may start this test now, and how they get in. 404 for an unknown test or a draft.</summary>
    [HttpGet("{id:guid}/access")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Respond(await _access.GetForCurrentStudentAsync(id, cancellationToken));
}
