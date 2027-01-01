using System.Text.Json;
using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Catalog;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Services;

public interface IExamPlanService
{
    /// <summary>The plans on sale and the free tests of each exam, for visitors.</summary>
    Task<Result<ExamPlanCatalogueDto>> ListPublicAsync(CancellationToken cancellationToken);

    /// <summary>The price of a plan on sale, with a coupon if one is given. The checkout charges exactly this.</summary>
    Task<Result<ExamPlanQuoteDto>> QuoteAsync(Guid id, string? couponCode, CancellationToken cancellationToken);

    Task<Result<AdminExamPlanListDto>> ListAdminAsync(CancellationToken cancellationToken);

    Task<Result<AdminExamPlanDto>> CreateCouponAsync(Guid id, CreateCouponRequest request, CancellationToken cancellationToken);

    /// <summary>Makes a plan when id is null, else changes that one.</summary>
    Task<Result<AdminExamPlanDto>> SaveAsync(Guid? id, SaveExamPlanRequest request, CancellationToken cancellationToken);

    Task<Result> SetFreeTestsAsync(string examCode, SetFreeTestsRequest request, CancellationToken cancellationToken);

    Task<Result<GivePlanResult>> GiveAsync(Guid planId, GivePlanRequest request, CancellationToken cancellationToken);

    Task<Result> RevokeAsync(Guid studentPlanId, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<StudentPlanRecord>>> ListHoldersAsync(Guid planId, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<ExamPlanChangeDto>>> ListChangesAsync(CancellationToken cancellationToken);
}

public sealed class ExamPlanService : IExamPlanService
{
    private const int ChangesShown = 100;

    private readonly IExamPlanRepository _plans;
    private readonly ISubscriptionRepository _students;
    private readonly ISeriesRepository _coupons;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantContext _tenantContext;
    private readonly IClock _clock;
    private readonly IValidator<SaveExamPlanRequest> _saveValidator;
    private readonly IValidator<SetFreeTestsRequest> _freeValidator;
    private readonly IValidator<GivePlanRequest> _giveValidator;
    private readonly IValidator<CreateCouponRequest> _couponValidator;

    public ExamPlanService(
        IExamPlanRepository plans,
        ISubscriptionRepository students,
        ISeriesRepository coupons,
        ICurrentUser currentUser,
        ITenantContext tenantContext,
        IClock clock,
        IValidator<SaveExamPlanRequest> saveValidator,
        IValidator<SetFreeTestsRequest> freeValidator,
        IValidator<GivePlanRequest> giveValidator,
        IValidator<CreateCouponRequest> couponValidator)
    {
        _plans = plans;
        _students = students;
        _coupons = coupons;
        _currentUser = currentUser;
        _tenantContext = tenantContext;
        _clock = clock;
        _saveValidator = saveValidator;
        _freeValidator = freeValidator;
        _giveValidator = giveValidator;
        _couponValidator = couponValidator;
    }

    public async Task<Result<ExamPlanCatalogueDto>> ListPublicAsync(CancellationToken cancellationToken)
    {
        if (_tenantContext.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var exams = await _plans.ListExamsAsync(tenantId, cancellationToken);
        var free = exams.ToDictionary(exam => exam.Code, exam => exam.FreeTestCount, StringComparer.Ordinal);
        var plans = (await _plans.ListAsync(tenantId, onSaleOnly: true, cancellationToken))
            .Select(plan => (Record: plan, Items: (IReadOnlyList<ExamPlanItem>)ItemsOf(plan)))
            .ToList();
        var onSale = plans.Select(plan => (plan.Record.Price, plan.Items)).ToList();

        return new ExamPlanCatalogueDto
        {
            Exams = exams.Select(ToDto).ToList(),
            Plans = plans.Select(plan => new ExamPlanDto
            {
                Id = plan.Record.Id,
                Name = plan.Record.Name,
                Summary = plan.Record.Summary,
                Price = plan.Record.Price,
                ValidityMonths = plan.Record.ValidityMonths,

                // A card never names more free tests than the exam has.
                Items = plan.Items
                    .Select(item => item.ExamCode is { } code && free.TryGetValue(code, out var most)
                        ? item with { FreeTests = Math.Min(item.FreeTests ?? most, most) }
                        : item with { FreeTests = null })
                    .ToList(),
                Saving = ExamPlanRules.Saving(plan.Record.Price, plan.Items, onSale),
            }).ToList(),
        };
    }

    public async Task<Result<ExamPlanQuoteDto>> QuoteAsync(Guid id, string? couponCode, CancellationToken cancellationToken)
    {
        if (_tenantContext.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var plan = (await _plans.ListAsync(tenantId, onSaleOnly: true, cancellationToken)).FirstOrDefault(item => item.Id == id);
        if (plan is null)
        {
            return Errors.ExamPlanNotFound;
        }

        var code = Pricing.NormalizeCode(couponCode);
        CouponTerms? terms = null;
        if (code.Length > 0)
        {
            terms = (await _coupons.FindCouponAsync(tenantId, code, cancellationToken))?.ToTerms();
            var problem = Pricing.CheckForPlan(terms, id, _clock.UtcNow);
            if (problem != CouponProblem.None)
            {
                return Errors.CouponInvalid(SeriesService.CouponMessage(problem, "plan"));
            }
        }

        var quote = Pricing.Quote(plan.Price, terms);
        return new ExamPlanQuoteDto
        {
            PlanId = id,
            Name = plan.Name,
            Price = quote.Price,
            Discount = quote.Discount,
            Payable = quote.Payable,
            CouponCode = terms is null ? null : code,
        };
    }

    public async Task<Result<AdminExamPlanDto>> CreateCouponAsync(Guid id, CreateCouponRequest request, CancellationToken cancellationToken)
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

        var plan = (await _plans.ListAsync(tenantId, onSaleOnly: false, cancellationToken)).FirstOrDefault(item => item.Id == id);
        if (plan is null)
        {
            return Errors.ExamPlanNotFound;
        }

        if (await _couponValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        // A fixed amount must leave something to pay.
        if (request.Kind == CouponKinds.Amount && request.Value >= plan.Price)
        {
            return Errors.ValidationField("value", plan.Price > 1
                ? $"Choose an amount between ₹1 and ₹{plan.Price - 1:0.##}."
                : "This plan is too cheap for an amount coupon. Use a percentage.");
        }

        if (request.EndsOn is { } endsOn && endsOn < CouponDates.TodayIn(_clock.UtcNow))
        {
            return Errors.ValidationField("endsOn", "The end date cannot be in the past.");
        }

        var created = await _coupons.CreateCouponAsync(
            tenantId,
            userId,
            new CouponWrite(
                Guid.CreateVersion7(),
                null,
                request.Code,
                request.Kind,
                request.Value,
                request.EndsOn is { } last ? CouponDates.EndsAtFor(last) : null,
                request.MaxUses,
                ExamPlanId: id),
            cancellationToken);
        if (created.IsFailure)
        {
            return created.Error;
        }

        return ToAdminDto(plan, await _coupons.ListPlanCouponsAsync(tenantId, [id], cancellationToken));
    }

    public async Task<Result<AdminExamPlanListDto>> ListAdminAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var exams = await _plans.ListExamsAsync(tenantId, cancellationToken);
        var plans = await _plans.ListAsync(tenantId, onSaleOnly: false, cancellationToken);
        var coupons = await _coupons.ListPlanCouponsAsync(tenantId, plans.Select(plan => plan.Id).ToList(), cancellationToken);
        return new AdminExamPlanListDto
        {
            Exams = exams.Select(ToDto).ToList(),
            Plans = plans.Select(plan => ToAdminDto(plan, coupons)).ToList(),
        };
    }

    public async Task<Result<AdminExamPlanDto>> SaveAsync(Guid? id, SaveExamPlanRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new SaveExamPlanRequest()) with
        {
            Name = (request?.Name ?? string.Empty).Trim(),
            Summary = (request?.Summary ?? string.Empty).Trim(),
            Items = request?.Items ?? [],
        };

        var invalid = await _saveValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var planId = id ?? Guid.CreateVersion7();
        var code = await _plans.SaveAsync(
            tenantId,
            userId,
            new ExamPlanWrite(planId, request.Name, request.Summary, request.Price, request.OnSale, WithSplit(request.Items)),
            isNew: id is null,
            cancellationToken);

        switch (code)
        {
            case PlanSaveCodes.Ok:
                var saved = (await _plans.ListAsync(tenantId, onSaleOnly: false, cancellationToken)).FirstOrDefault(plan => plan.Id == planId);
                return saved is null
                    ? Errors.ExamPlanNotFound
                    : ToAdminDto(saved, await _coupons.ListPlanCouponsAsync(tenantId, [planId], cancellationToken));
            case PlanSaveCodes.DuplicateName:
                return Errors.ValidationField("name", "There is already a plan with this name.");
            case PlanSaveCodes.UnknownItem:
                return Errors.ValidationField("items", "One of the exams or series is no longer there. Open the plan again.");
            case PlanSaveCodes.Locked:
                return Errors.ExamPlanLocked;
            default:
                return Errors.ExamPlanNotFound;
        }
    }

    public async Task<Result> SetFreeTestsAsync(string examCode, SetFreeTestsRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request ??= new SetFreeTestsRequest();
        var invalid = await _freeValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        return await _plans.SetFreeTestsAsync(tenantId, userId, examCode, request.FreeTestCount, cancellationToken)
            ? Result.Success()
            : Errors.ValidationField("exam", "Choose an exam from the list.");
    }

    public async Task<Result<GivePlanResult>> GiveAsync(Guid planId, GivePlanRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new GivePlanRequest()) with { Emails = request?.Emails ?? [] };
        var invalid = await _giveValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var plans = await _plans.ListAsync(tenantId, onSaleOnly: false, cancellationToken);
        if (plans.All(plan => plan.Id != planId))
        {
            return Errors.ExamPlanNotFound;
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

        var students = await _students.FindStudentsByEmailAsync(tenantId, wanted.Keys.ToList(), cancellationToken);
        var given = 0;
        var extended = 0;
        foreach (var student in students)
        {
            var grant = await _plans.GiveAsync(tenantId, userId, student.Id, planId, request.PricePaid, _clock.UtcNow, cancellationToken);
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
                given++;
            }
        }

        var found = students.Select(student => student.EmailKey).ToHashSet(StringComparer.Ordinal);
        return new GivePlanResult
        {
            Given = given,
            Extended = extended,
            NotFound = wanted.Where(pair => !found.Contains(pair.Key)).Select(pair => pair.Value).ToList(),
        };
    }

    public async Task<Result> RevokeAsync(Guid studentPlanId, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        return await _plans.RevokeAsync(tenantId, userId, studentPlanId, cancellationToken)
            ? Result.Success()
            : Errors.StudentPlanNotFound;
    }

    public async Task<Result<IReadOnlyList<StudentPlanRecord>>> ListHoldersAsync(Guid planId, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        return Result<IReadOnlyList<StudentPlanRecord>>.Success(await _plans.ListHoldersAsync(tenantId, planId, cancellationToken));
    }

    public async Task<Result<IReadOnlyList<ExamPlanChangeDto>>> ListChangesAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var changes = await _plans.ListChangesAsync(tenantId, ChangesShown, cancellationToken);
        return Result<IReadOnlyList<ExamPlanChangeDto>>.Success(changes.Select(change => new ExamPlanChangeDto
        {
            Action = change.Action,
            Subject = change.Subject,
            StudentName = change.StudentName,
            OldValue = Json(change.OldValue),
            NewValue = Json(change.NewValue),
            ChangedByName = change.ChangedByName,
            CreatedAt = change.CreatedAt,
        }).ToList());
    }

    /// <summary>Gives each exam of a combo its share of the free tests where the Admin gave no number.</summary>
    private static IReadOnlyList<ExamPlanItem> WithSplit(IReadOnlyList<ExamPlanItem> items)
    {
        var exams = items.Count(item => item.ExamCode is not null);
        var shares = exams > 1 ? ExamPlanRules.SplitFreeTests(exams) : [];
        var next = 0;

        return items.Select(item =>
        {
            if (item.ExamCode is null)
            {
                return item with { SeriesName = null, FreeTests = null };
            }

            var share = exams > 1 ? shares[next++] : (int?)null;
            return item with { SeriesName = null, FreeTests = item.FreeTests ?? share };
        }).ToList();
    }

    private static List<ExamPlanItem> ItemsOf(ExamPlanRecord plan) =>
        JsonSerializer.Deserialize<List<ExamPlanItem>>(plan.Items, JsonSerializerOptions.Web) ?? [];

    private static JsonElement? Json(string? text) => text is null ? null : JsonSerializer.Deserialize<JsonElement>(text);

    private static ExamFreeTestsDto ToDto(ExamFreeTests exam) => new() { Code = exam.Code, Name = exam.Name, FreeTestCount = exam.FreeTestCount };

    private static AdminExamPlanDto ToAdminDto(ExamPlanRecord plan, IEnumerable<CouponRecord> coupons) => new()
    {
        Id = plan.Id,
        Name = plan.Name,
        Summary = plan.Summary,
        Price = plan.Price,
        ValidityMonths = plan.ValidityMonths,
        OnSale = plan.IsOnSale,
        TimesGiven = plan.TimesGiven,
        Items = ItemsOf(plan),
        Coupons = coupons.Where(coupon => coupon.ExamPlanId == plan.Id).Select(coupon => coupon.ToDto()).ToList(),
    };
}
