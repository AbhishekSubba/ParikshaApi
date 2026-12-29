using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pariksha.Application.Dtos;
using Pariksha.Application.Services;
using Pariksha.Domain.Identity;

namespace Pariksha.Api.Controllers;

/// <summary>Series, prices, coupons and manual access. Only the institute admin. The same routes as the React app's adminSeries.api.ts.</summary>
[Route("api/v1/admin/series")]
[Authorize(Roles = Roles.InstituteAdmin)]
public sealed class AdminSeriesController : ApiControllerBase
{
    private readonly ISeriesService _series;

    public AdminSeriesController(ISeriesService series)
    {
        _series = series;
    }

    /// <summary>Every series with its price, enrolments and coupons, and the totals above the list.</summary>
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        Respond(await _series.ListAdminAsync(cancellationToken));

    /// <summary>Starts a new series as a draft. Students cannot see it until it is published.</summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateSeriesRequest request, CancellationToken cancellationToken) =>
        RespondCreated(await _series.CreateAsync(request, cancellationToken), series => $"/api/v1/admin/series/{series.Id}");

    /// <summary>Changes the name, the tagline or whether the series is published.</summary>
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateSeriesRequest request, CancellationToken cancellationToken) =>
        Respond(await _series.UpdateAsync(id, request, cancellationToken));

    /// <summary>Changes the price, the MRP, how long the series stays open and how many tests are free.</summary>
    [HttpPut("{id:guid}/pricing")]
    public async Task<IActionResult> UpdatePricing(Guid id, [FromBody] UpdatePricingRequest request, CancellationToken cancellationToken) =>
        Respond(await _series.UpdatePricingAsync(id, request, cancellationToken));

    /// <summary>Adds a coupon code to a series. Returns the series with its coupons.</summary>
    [HttpPost("{id:guid}/coupons")]
    public async Task<IActionResult> CreateCoupon(Guid id, [FromBody] CreateCouponRequest request, CancellationToken cancellationToken) =>
        Respond(await _series.CreateCouponAsync(id, request, cancellationToken));

    /// <summary>Gives students the series without payment, by email.</summary>
    [HttpPost("{id:guid}/grants")]
    public async Task<IActionResult> Grant(Guid id, [FromBody] GrantSeriesRequest request, CancellationToken cancellationToken) =>
        Respond(await _series.GrantAsync(id, request, cancellationToken));

    /// <summary>Takes the series away from one student.</summary>
    [HttpDelete("{id:guid}/grants/{studentId:guid}")]
    public async Task<IActionResult> Revoke(Guid id, Guid studentId, CancellationToken cancellationToken) =>
        RespondNoContent(await _series.RevokeAsync(id, studentId, cancellationToken));
}
