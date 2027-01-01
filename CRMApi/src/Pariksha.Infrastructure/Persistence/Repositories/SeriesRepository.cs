using Npgsql;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Catalog;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class SeriesRepository : ISeriesRepository
{
    private const string ListRoutine = "fn_series_list";

    private const string CreateRoutine =
        "fn_series_create";

    private readonly IDbExecutor _db;

    public SeriesRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<IReadOnlyList<SeriesRecord>> ListAsync(Guid tenantId, bool publishedOnly, CancellationToken cancellationToken) =>
        _db.QueryAsync<SeriesRecord>(
            DbScope.ForTenant(tenantId),
            ListRoutine,
            new { tenantId, id = (Guid?)null, slug = (string?)null, publishedOnly },
            cancellationToken);

    public Task<SeriesRecord?> GetAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<SeriesRecord>(
            DbScope.ForTenant(tenantId),
            ListRoutine,
            new { tenantId, id = (Guid?)id, slug = (string?)null, publishedOnly = false },
            cancellationToken);

    public Task<SeriesRecord?> GetPublishedBySlugAsync(Guid tenantId, string slug, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<SeriesRecord>(
            DbScope.ForTenant(tenantId),
            ListRoutine,
            new { tenantId, id = (Guid?)null, slug = (string?)slug, publishedOnly = true },
            cancellationToken);

    public Task<IReadOnlyList<SeriesOptionRecord>> ListOptionsAsync(Guid tenantId, CancellationToken cancellationToken) =>
        _db.QueryAsync<SeriesOptionRecord>(
            DbScope.ForTenant(tenantId),
            "fn_series_options",
            new { tenantId },
            cancellationToken);

    public async Task<SeriesSummaryRecord> GetSummaryAsync(Guid tenantId, CancellationToken cancellationToken) =>
        await _db.QueryFirstOrDefaultAsync<SeriesSummaryRecord>(
            DbScope.ForTenant(tenantId),
            "fn_series_summary",
            new { tenantId },
            cancellationToken) ?? new SeriesSummaryRecord();

    public Task<IReadOnlyList<SeriesTestRecord>> ListTestsAsync(Guid tenantId, Guid seriesId, CancellationToken cancellationToken) =>
        _db.QueryAsync<SeriesTestRecord>(
            DbScope.ForTenant(tenantId),
            "fn_series_tests",
            new { tenantId, seriesId },
            cancellationToken);

    public async Task<Result<SeriesCreated>> CreateAsync(Guid tenantId, Guid userId, Guid id, SeriesWrite series, CancellationToken cancellationToken)
    {
        try
        {
            var created = await _db.QueryFirstOrDefaultAsync<SeriesCreated>(
                DbScope.ForTenant(tenantId),
                CreateRoutine,
                new
                {
                    tenantId,
                    userId,
                    id,
                    examCode = series.ExamCode,
                    slugBase = series.SlugBase,
                    name = series.Name,
                    tagline = series.Tagline,
                    descriptionHtml = series.DescriptionHtml,
                    features = series.Features.ToArray(),
                    price = series.Price,
                    mrp = series.Mrp,
                    validityMonths = series.ValidityMonths,
                    freeTestCount = series.FreeTestCount,
                    kind = series.Kind,
                },
                cancellationToken);

            return created ?? new SeriesCreated { Id = id };
        }
        catch (PostgresException exception) when (PostgresErrors.IsUnknownExam(exception))
        {
            return Errors.ValidationField("exam", "Choose an exam: JEE Main, JEE Advanced, NEET UG, UPSC Prelims, SSC CGL, SSC CHSL, Bank PO, Bank Clerk or RRB NTPC.");
        }
    }

    public Task<bool> UpdateAsync(Guid tenantId, Guid userId, Guid id, string name, string tagline, string status, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(
            DbScope.ForTenant(tenantId),
            "fn_series_update",
            new { tenantId, userId, id, name, tagline, status },
            cancellationToken);

    public Task<bool> UpdatePricingAsync(
        Guid tenantId, Guid userId, Guid id, decimal price, decimal mrp, int validityMonths, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(
            DbScope.ForTenant(tenantId),
            "fn_series_update_pricing",
            new { tenantId, userId, id, price, mrp, validityMonths },
            cancellationToken);

    public Task<IReadOnlyList<CouponRecord>> ListCouponsAsync(Guid tenantId, IReadOnlyCollection<Guid> seriesIds, CancellationToken cancellationToken) =>
        _db.QueryAsync<CouponRecord>(
            DbScope.ForTenant(tenantId),
            "fn_coupons_list",
            new { tenantId, seriesIds = seriesIds.ToArray() },
            cancellationToken);

    public Task<IReadOnlyList<CouponRecord>> ListPlanCouponsAsync(Guid tenantId, IReadOnlyCollection<Guid> examPlanIds, CancellationToken cancellationToken) =>
        _db.QueryAsync<CouponRecord>(
            DbScope.ForTenant(tenantId),
            "fn_coupons_list",
            new { tenantId, seriesIds = Array.Empty<Guid>(), examPlanIds = examPlanIds.ToArray() },
            cancellationToken);

    public Task<CouponRecord?> FindCouponAsync(Guid tenantId, string code, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<CouponRecord>(
            DbScope.ForTenant(tenantId),
            "fn_coupons_find",
            new { tenantId, code },
            cancellationToken);

    public async Task<Result> CreateCouponAsync(Guid tenantId, Guid userId, CouponWrite coupon, CancellationToken cancellationToken)
    {
        try
        {
            await _db.ExecuteAsync(
                DbScope.ForTenant(tenantId),
                "fn_coupons_create",
                new
                {
                    tenantId,
                    userId,
                    id = coupon.Id,
                    seriesId = coupon.SeriesId,
                    code = coupon.Code,
                    kind = coupon.Kind,
                    value = coupon.Value,
                    endsAt = coupon.EndsAt,
                    maxUses = coupon.MaxUses,
                    examPlanId = coupon.ExamPlanId,
                },
                cancellationToken);

            return Result.Success();
        }
        catch (PostgresException exception) when (PostgresErrors.IsUnique(exception, "ux_series_coupons_code"))
        {
            return Errors.ValidationField("code", "This code is already in use. Choose a different one.");
        }
        catch (PostgresException exception) when (PostgresErrors.IsCheckViolation(exception))
        {
            return Errors.ValidationField("value", "This discount is not allowed. Choose another value.");
        }
    }
}
