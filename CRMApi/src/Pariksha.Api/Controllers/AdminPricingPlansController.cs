using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>What the cards of the pricing page show. Only an Admin. The same routes as the React app's adminSeries.api.ts.</summary>
[Route("api/v1/admin/pricing-plans")]
[Authorize(Roles = Roles.AdminList)]
public sealed class AdminPricingPlansController : ApiControllerBase
{
    private readonly IPricingPlanService _plans;

    public AdminPricingPlansController(IPricingPlanService plans)
    {
        _plans = plans;
    }

    /// <summary>Every card in full, also the hidden ones.</summary>
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Respond(await _plans.ListAdminAsync(cancellationToken));

    /// <summary>Adds a card at the end of the page.</summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePricingPlanRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _plans.CreateAsync(request, cancellationToken), plan => $"/api/v1/admin/pricing-plans/{plan.Id}");

    /// <summary>Changes the text of a card and which parts of it visitors see.</summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, [FromBody] UpdatePricingPlanRequest request, CancellationToken cancellationToken) =>
        Respond(await _plans.UpdateAsync(id, request, cancellationToken));
}
