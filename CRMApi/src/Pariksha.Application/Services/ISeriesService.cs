using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>Test series: the admin screens, and the public pages a student sees before buying.</summary>
public interface ISeriesService
{
    // Admin

    /// <summary>Every series with its price, enrolments and coupons.</summary>
    Task<Result<AdminSeriesListDto>> ListAdminAsync(CancellationToken cancellationToken);

    /// <summary>Every series for a drop-down, with no money in it, so teachers can use it too.</summary>
    Task<Result<IReadOnlyList<SeriesOptionDto>>> ListOptionsAsync(CancellationToken cancellationToken);

    /// <summary>Starts a series as a draft.</summary>
    Task<Result<AdminSeriesDto>> CreateAsync(CreateSeriesRequest request, CancellationToken cancellationToken);

    /// <summary>Changes the name, the tagline or whether the series is published. Publishing needs at least one test.</summary>
    Task<Result<AdminSeriesDto>> UpdateAsync(Guid id, UpdateSeriesRequest request, CancellationToken cancellationToken);

    /// <summary>Changes the price, the MRP, the length and how many tests are free. Students who already bought keep what they paid.</summary>
    Task<Result<AdminSeriesDto>> UpdatePricingAsync(Guid id, UpdatePricingRequest request, CancellationToken cancellationToken);

    /// <summary>Adds a coupon code to a series. Returns the series with its coupons.</summary>
    Task<Result<AdminSeriesDto>> CreateCouponAsync(Guid id, CreateCouponRequest request, CancellationToken cancellationToken);

    /// <summary>Gives students a series without payment, by email.</summary>
    Task<Result<GrantSeriesResult>> GrantAsync(Guid id, GrantSeriesRequest request, CancellationToken cancellationToken);

    /// <summary>Takes a series away from one student.</summary>
    Task<Result> RevokeAsync(Guid id, Guid studentId, CancellationToken cancellationToken);

    // Public

    /// <summary>The published series of the institute named in the X-Tenant header.</summary>
    Task<Result<IReadOnlyList<TestSeriesDto>>> ListPublishedAsync(CancellationToken cancellationToken);

    /// <summary>One published series with its tests, found by the slug in the public address.</summary>
    Task<Result<TestSeriesDetailDto>> GetBySlugAsync(string slug, CancellationToken cancellationToken);

    /// <summary>The price for a series, with a coupon if one is given.</summary>
    Task<Result<QuoteDto>> QuoteAsync(string slug, string? couponCode, CancellationToken cancellationToken);
}
