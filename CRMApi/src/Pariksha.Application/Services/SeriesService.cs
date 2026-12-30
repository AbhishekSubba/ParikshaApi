using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Assessment;
using Pariksha.Domain.Catalog;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Services;

public sealed class SeriesService : ISeriesService
{
    private readonly ISeriesRepository _series;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantContext _tenantContext;
    private readonly IClock _clock;
    private readonly IValidator<CreateSeriesRequest> _createValidator;
    private readonly IValidator<UpdateSeriesRequest> _updateValidator;
    private readonly IValidator<UpdatePricingRequest> _pricingValidator;
    private readonly IValidator<CreateCouponRequest> _couponValidator;
    private readonly IValidator<GrantSeriesRequest> _grantValidator;

    public SeriesService(
        ISeriesRepository series,
        ISubscriptionRepository subscriptions,
        ICurrentUser currentUser,
        ITenantContext tenantContext,
        IClock clock,
        IValidator<CreateSeriesRequest> createValidator,
        IValidator<UpdateSeriesRequest> updateValidator,
        IValidator<UpdatePricingRequest> pricingValidator,
        IValidator<CreateCouponRequest> couponValidator,
        IValidator<GrantSeriesRequest> grantValidator)
    {
        _series = series;
        _subscriptions = subscriptions;
        _currentUser = currentUser;
        _tenantContext = tenantContext;
        _clock = clock;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _pricingValidator = pricingValidator;
        _couponValidator = couponValidator;
        _grantValidator = grantValidator;
    }

    // ------------------------------------------------------------------ Admin: reading

    public async Task<Result<AdminSeriesListDto>> ListAdminAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var series = await _series.ListAsync(tenantId, publishedOnly: false, cancellationToken);
        var coupons = await _series.ListCouponsAsync(tenantId, series.Select(item => item.Id).ToList(), cancellationToken);
        var summary = await _series.GetSummaryAsync(tenantId, cancellationToken);

        return new AdminSeriesListDto
        {
            Items = series
                .Select(item => item.ToAdminDto(coupons.Where(coupon => coupon.SeriesId == item.Id)))
                .ToList(),
            Summary = summary.ToDto(),
        };
    }

    public async Task<Result<IReadOnlyList<SeriesOptionDto>>> ListOptionsAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var options = await _series.ListOptionsAsync(tenantId, cancellationToken);
        IReadOnlyList<SeriesOptionDto> items = options.Select(option => option.ToDto()).ToList();
        return Result<IReadOnlyList<SeriesOptionDto>>.Success(items);
    }

    // ------------------------------------------------------------------ Admin: writing

    public async Task<Result<AdminSeriesDto>> CreateAsync(CreateSeriesRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new CreateSeriesRequest()) with
        {
            Name = (request?.Name ?? string.Empty).Trim(),
            Exam = (request?.Exam ?? string.Empty).Trim(),
            Kind = string.IsNullOrWhiteSpace(request?.Kind) ? SeriesKinds.TestSeries : request.Kind.Trim(),
        };

        var details = await DetailsOf(_createValidator, request, cancellationToken);

        var existing = await _series.ListAsync(tenantId, publishedOnly: false, cancellationToken);
        if (existing.Any(item => string.Equals(item.Name.Trim(), request.Name, StringComparison.OrdinalIgnoreCase)))
        {
            Add(details, "name", "There is already a series with this name. Use a different name.");
        }

        if (details.Count > 0)
        {
            return Errors.Validation(details.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray()));
        }

        var pattern = ExamPatterns.Find(request.Exam)!;
        var isPreviousYear = request.Kind == SeriesKinds.PreviousYear;
        var id = Guid.CreateVersion7();
        var created = await _series.CreateAsync(
            tenantId,
            userId,
            id,
            new SeriesWrite(
                pattern.Code,
                SeriesSlug.From(request.Name),
                request.Name,
                SeriesText.DefaultTagline(pattern.ShortName),
                string.Empty,
                SeriesText.DefaultFeatures(pattern.ShortName),
                isPreviousYear ? 0m : request.Price,
                isPreviousYear ? 0m : request.Mrp,
                isPreviousYear ? SeriesLimits.MaxValidityMonths : request.ValidityMonths,
                0,
                request.Kind!),
            cancellationToken);
        if (created.IsFailure)
        {
            return created.Error;
        }

        // The id the database answers with is the one to read back (it is the one that was passed in).
        return await LoadAdminAsync(tenantId, created.Value.Id, cancellationToken);
    }

    public async Task<Result<AdminSeriesDto>> UpdateAsync(Guid id, UpdateSeriesRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new UpdateSeriesRequest()) with
        {
            Name = (request?.Name ?? string.Empty).Trim(),
            Tagline = (request?.Tagline ?? string.Empty).Trim(),
            Status = (request?.Status ?? string.Empty).Trim(),
        };

        var series = await _series.GetAsync(tenantId, id, cancellationToken);
        if (series is null)
        {
            return Errors.SeriesNotFound;
        }

        var details = await DetailsOf(_updateValidator, request, cancellationToken);

        // Students cannot see a series with nothing to attempt, so it cannot be published until it has a test.
        if (request.Status == SeriesStatuses.Published && series.Status != SeriesStatuses.Published && series.TestCount == 0)
        {
            Add(details, "status", "Add at least one test to this series before you publish it.");
        }

        if (details.Count > 0)
        {
            return Errors.Validation(details.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray()));
        }

        if (!await _series.UpdateAsync(tenantId, userId, id, request.Name, request.Tagline, request.Status, cancellationToken))
        {
            return Errors.SeriesNotFound;
        }

        return await LoadAdminAsync(tenantId, id, cancellationToken);
    }

    public async Task<Result<AdminSeriesDto>> UpdatePricingAsync(Guid id, UpdatePricingRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request ??= new UpdatePricingRequest();

        var series = await _series.GetAsync(tenantId, id, cancellationToken);
        if (series is null)
        {
            return Errors.SeriesNotFound;
        }

        if (series.Kind == SeriesKinds.PreviousYear)
        {
            return Errors.ValidationField("price", "Previous-year papers are free for everyone, so they have no price.");
        }

        var details = await DetailsOf(_pricingValidator, request, cancellationToken);

        var mostFree = Math.Max(series.TestCount, 1);
        if (request.FreeTestCount is < 0 || request.FreeTestCount > mostFree)
        {
            details["freeTestCount"] = [$"Choose between 0 and {mostFree} free tests."];
        }

        if (details.Count > 0)
        {
            return Errors.Validation(details.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray()));
        }

        var updated = await _series.UpdatePricingAsync(
            tenantId, userId, id, request.Price, request.Mrp, request.ValidityMonths, request.FreeTestCount, cancellationToken);
        if (!updated)
        {
            return Errors.SeriesNotFound;
        }

        return await LoadAdminAsync(tenantId, id, cancellationToken);
    }

    public async Task<Result<AdminSeriesDto>> CreateCouponAsync(Guid id, CreateCouponRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new CreateCouponRequest()) with
        {
            Code = Pricing.NormalizeCode(request?.Code),
            Kind = (request?.Kind ?? string.Empty).Trim(),
        };

        var series = await _series.GetAsync(tenantId, id, cancellationToken);
        if (series is null)
        {
            return Errors.SeriesNotFound;
        }

        if (series.Kind == SeriesKinds.PreviousYear)
        {
            return Errors.ValidationField("code", "Previous-year papers are free for everyone, so they need no coupon.");
        }

        var details = await DetailsOf(_couponValidator, request, cancellationToken);

        // A fixed amount must leave something to pay.
        if (request.Kind == CouponKinds.Amount && request.Value >= series.Price && !details.ContainsKey("value"))
        {
            Add(details, "value", series.Price > 1
                ? $"Choose an amount between ₹1 and ₹{series.Price - 1:0.##}."
                : "This series is too cheap for an amount coupon. Use a percentage.");
        }

        if (request.EndsOn is { } endsOn && endsOn < CouponDates.TodayIn(_clock.UtcNow))
        {
            Add(details, "endsOn", "The end date cannot be in the past.");
        }

        if (details.Count > 0)
        {
            return Errors.Validation(details.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray()));
        }

        var created = await _series.CreateCouponAsync(
            tenantId,
            userId,
            new CouponWrite(
                Guid.CreateVersion7(),
                id,
                request.Code,
                request.Kind,
                request.Value,
                request.EndsOn is { } last ? CouponDates.EndsAtFor(last) : null,
                request.MaxUses),
            cancellationToken);
        if (created.IsFailure)
        {
            return created.Error;
        }

        return await LoadAdminAsync(tenantId, id, cancellationToken);
    }

    public async Task<Result<GrantSeriesResult>> GrantAsync(Guid id, GrantSeriesRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new GrantSeriesRequest()) with { Emails = request?.Emails ?? [] };

        var invalid = await _grantValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var series = await _series.GetAsync(tenantId, id, cancellationToken);
        if (series is null)
        {
            return Errors.SeriesNotFound;
        }

        var now = _clock.UtcNow;
        DateTimeOffset validUntil;
        if (request.ValidUntil is { } lastDay)
        {
            if (lastDay < CouponDates.TodayIn(now))
            {
                return Errors.ValidationField("validUntil", "The last day cannot be in the past.");
            }

            validUntil = CouponDates.EndsAtFor(lastDay);
        }
        else
        {
            validUntil = now.AddMonths(series.ValidityMonths);
        }

        // Two spellings of one Gmail address are one student, so the emails are matched by key.
        var wanted = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var typed in request.Emails)
        {
            if (EmailNormalizer.TryNormalize(typed, out var email, out var key))
            {
                wanted.TryAdd(key, email);
            }
        }

        var students = await _subscriptions.FindStudentsByEmailAsync(tenantId, wanted.Keys.ToList(), cancellationToken);

        var granted = 0;
        var extended = 0;
        foreach (var student in students)
        {
            var grant = await _subscriptions.GrantAsync(
                tenantId, userId, student.Id, id, SubscriptionSources.Manual, null, null, 0, now, validUntil, cancellationToken);
            if (grant is null)
            {
                continue;
            }

            if (grant.Extended)
            {
                extended++;
            }
            else
            {
                granted++;
            }
        }

        var found = students.Select(student => student.EmailKey).ToHashSet(StringComparer.Ordinal);
        return new GrantSeriesResult
        {
            Granted = granted,
            Extended = extended,
            NotFound = wanted.Where(pair => !found.Contains(pair.Key)).Select(pair => pair.Value).ToList(),
        };
    }

    public async Task<Result> RevokeAsync(Guid id, Guid studentId, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        return await _subscriptions.RevokeAsync(tenantId, studentId, id, cancellationToken)
            ? Result.Success()
            : Errors.SubscriptionNotFound;
    }

    // ------------------------------------------------------------------ Public

    public async Task<Result<IReadOnlyList<TestSeriesDto>>> ListPublishedAsync(CancellationToken cancellationToken)
    {
        if (_tenantContext.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var series = await _series.ListAsync(tenantId, publishedOnly: true, cancellationToken);
        IReadOnlyList<TestSeriesDto> items = series.Select(item => item.ToPublicDto()).ToList();
        return Result<IReadOnlyList<TestSeriesDto>>.Success(items);
    }

    public async Task<Result<TestSeriesDetailDto>> GetBySlugAsync(string slug, CancellationToken cancellationToken)
    {
        if (_tenantContext.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var series = await _series.GetPublishedBySlugAsync(tenantId, (slug ?? string.Empty).Trim().ToLowerInvariant(), cancellationToken);
        if (series is null)
        {
            return Errors.SeriesNotFound;
        }

        var tests = await _series.ListTestsAsync(tenantId, series.Id, cancellationToken);
        return series.ToDetailDto(tests);
    }

    public async Task<Result<QuoteDto>> QuoteAsync(string slug, string? couponCode, CancellationToken cancellationToken)
    {
        if (_tenantContext.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var series = await _series.GetPublishedBySlugAsync(tenantId, (slug ?? string.Empty).Trim().ToLowerInvariant(), cancellationToken);
        if (series is null)
        {
            return Errors.SeriesNotFound;
        }

        var code = Pricing.NormalizeCode(couponCode);
        if (code.Length == 0)
        {
            return new QuoteDto { SeriesId = series.Id, Price = series.Price, Discount = 0, Payable = series.Price };
        }

        var coupon = await _series.FindCouponAsync(tenantId, code, cancellationToken);
        var terms = coupon?.ToTerms();

        var problem = Pricing.Check(terms, series.Id, _clock.UtcNow);
        if (problem != CouponProblem.None)
        {
            return Errors.CouponInvalid(MessageFor(problem));
        }

        var quote = Pricing.Quote(series.Price, terms);
        return new QuoteDto
        {
            SeriesId = series.Id,
            Price = quote.Price,
            Discount = quote.Discount,
            Payable = quote.Payable,
            CouponCode = code,
        };
    }

    // ------------------------------------------------------------------ Helpers

    private async Task<Result<AdminSeriesDto>> LoadAdminAsync(Guid tenantId, Guid id, CancellationToken cancellationToken)
    {
        var series = await _series.GetAsync(tenantId, id, cancellationToken);
        if (series is null)
        {
            return Errors.SeriesNotFound;
        }

        var coupons = await _series.ListCouponsAsync(tenantId, [id], cancellationToken);
        return series.ToAdminDto(coupons);
    }

    private static async Task<Dictionary<string, List<string>>> DetailsOf<T>(IValidator<T> validator, T request, CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);
        var details = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var failure in result.Errors)
        {
            var name = failure.PropertyName.Length == 0 ? "request" : char.ToLowerInvariant(failure.PropertyName[0]) + failure.PropertyName[1..];
            Add(details, name, failure.ErrorMessage);
        }

        return details;
    }

    private static void Add(Dictionary<string, List<string>> details, string field, string message)
    {
        if (!details.TryGetValue(field, out var messages))
        {
            messages = [];
            details[field] = messages;
        }

        if (!messages.Contains(message))
        {
            messages.Add(message);
        }
    }

    private static string MessageFor(CouponProblem problem) => problem switch
    {
        CouponProblem.WrongSeries => "This coupon is not valid for this series.",
        CouponProblem.Inactive => "This coupon is no longer active.",
        CouponProblem.NotStarted => "This coupon is not active yet.",
        CouponProblem.Expired => "This coupon has expired.",
        CouponProblem.UsedUp => "This coupon has been used the maximum number of times.",
        _ => "This coupon code is not valid.",
    };
}
