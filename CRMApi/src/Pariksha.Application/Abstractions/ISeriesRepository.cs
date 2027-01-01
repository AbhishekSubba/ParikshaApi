using Pariksha.Application.Common;
using Pariksha.Domain.Catalog;

namespace Pariksha.Application.Abstractions;

/// <summary>Everything the database needs to start a series.</summary>
public sealed record SeriesWrite(
    string ExamCode,
    string SlugBase,
    string Name,
    string Tagline,
    string DescriptionHtml,
    IReadOnlyList<string> Features,
    decimal Price,
    decimal Mrp,
    int ValidityMonths,
    int FreeTestCount,
    string Kind);

public sealed record CouponWrite(
    Guid Id,
    Guid? SeriesId,
    string Code,
    string Kind,
    decimal Value,
    DateTimeOffset? EndsAt,
    int? MaxUses,
    Guid? ExamPlanId = null);

public interface ISeriesRepository
{
    /// <summary>Every series of the institute, or only the published ones, with counts.</summary>
    Task<IReadOnlyList<SeriesRecord>> ListAsync(Guid tenantId, bool publishedOnly, CancellationToken cancellationToken);

    Task<SeriesRecord?> GetAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>A published series by the slug in its public address.</summary>
    Task<SeriesRecord?> GetPublishedBySlugAsync(Guid tenantId, string slug, CancellationToken cancellationToken);

    Task<IReadOnlyList<SeriesOptionRecord>> ListOptionsAsync(Guid tenantId, CancellationToken cancellationToken);

    Task<SeriesSummaryRecord> GetSummaryAsync(Guid tenantId, CancellationToken cancellationToken);

    /// <summary>The scheduled, live and finished tests of a series by opening date. Drafts are left out.</summary>
    Task<IReadOnlyList<SeriesTestRecord>> ListTestsAsync(Guid tenantId, Guid seriesId, CancellationToken cancellationToken);

    /// <summary>Fails with a validation error on exam when the exam code is not known.</summary>
    Task<Result<SeriesCreated>> CreateAsync(Guid tenantId, Guid userId, Guid id, SeriesWrite series, CancellationToken cancellationToken);

    /// <summary>Returns false for an unknown series.</summary>
    Task<bool> UpdateAsync(Guid tenantId, Guid userId, Guid id, string name, string tagline, string status, CancellationToken cancellationToken);

    /// <summary>Returns false for an unknown series.</summary>
    Task<bool> UpdatePricingAsync(Guid tenantId, Guid userId, Guid id, decimal price, decimal mrp, int validityMonths, CancellationToken cancellationToken);

    Task<IReadOnlyList<CouponRecord>> ListCouponsAsync(Guid tenantId, IReadOnlyCollection<Guid> seriesIds, CancellationToken cancellationToken);

    /// <summary>The coupons of some yearly exam plans.</summary>
    Task<IReadOnlyList<CouponRecord>> ListPlanCouponsAsync(Guid tenantId, IReadOnlyCollection<Guid> examPlanIds, CancellationToken cancellationToken);

    Task<CouponRecord?> FindCouponAsync(Guid tenantId, string code, CancellationToken cancellationToken);

    /// <summary>Fails with a validation error on code when the code is already used.</summary>
    Task<Result> CreateCouponAsync(Guid tenantId, Guid userId, CouponWrite coupon, CancellationToken cancellationToken);
}
