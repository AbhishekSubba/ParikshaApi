using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>Yearly plans, free tests per exam, and giving a plan to students. Only an Admin.</summary>
[Route("api/v1/admin/exam-plans")]
[Authorize(Roles = Roles.AdminList)]
public sealed class AdminExamPlansController : ApiControllerBase
{
    private readonly IExamPlanService _plans;

    public AdminExamPlansController(IExamPlanService plans)
    {
        _plans = plans;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Respond(await _plans.ListAdminAsync(cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveExamPlanRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _plans.SaveAsync(null, request, cancellationToken), plan => $"/api/v1/admin/exam-plans/{plan.Id}");

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveExamPlanRequest request, CancellationToken cancellationToken) =>
        Respond(await _plans.SaveAsync(id, request, cancellationToken));

    [HttpPut("free-tests/{examCode}")]
    public async Task<IActionResult> SetFreeTests(string examCode, [FromBody] SetFreeTestsRequest request, CancellationToken cancellationToken) =>
        RespondNoContent(await _plans.SetFreeTestsAsync(examCode, request, cancellationToken));

    /// <summary>Adds a coupon code to a plan. Returns the plan with its coupons.</summary>
    [HttpPost("{id:guid}/coupons")]
    public async Task<IActionResult> CreateCoupon(Guid id, [FromBody] CreateCouponRequest request, CancellationToken cancellationToken) =>
        Respond(await _plans.CreateCouponAsync(id, request, cancellationToken));

    /// <summary>Gives students the plan, by email.</summary>
    [HttpPost("{id:guid}/students")]
    public async Task<IActionResult> Give(Guid id, [FromBody] GivePlanRequest request, CancellationToken cancellationToken) =>
        Respond(await _plans.GiveAsync(id, request, cancellationToken));

    [HttpGet("{id:guid}/students")]
    public async Task<IActionResult> Holders(Guid id, CancellationToken cancellationToken) =>
        Respond(await _plans.ListHoldersAsync(id, cancellationToken));

    /// <summary>Takes back one plan a student got.</summary>
    [HttpDelete("students/{studentPlanId:guid}")]
    public async Task<IActionResult> Revoke(Guid studentPlanId, CancellationToken cancellationToken) =>
        RespondNoContent(await _plans.RevokeAsync(studentPlanId, cancellationToken));

    [HttpGet("changes")]
    public async Task<IActionResult> Changes(CancellationToken cancellationToken) =>
        Respond(await _plans.ListChangesAsync(cancellationToken));
}
