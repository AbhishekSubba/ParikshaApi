using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Services;

public sealed class LeadService : ILeadService
{
    /// <summary>A follow-up may be booked for a time that passed a moment ago: the form was open for a while.</summary>
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(5);

    private readonly ILeadRepository _leads;
    private readonly IAccountRepository _accounts;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<CreateLeadRequest> _createValidator;
    private readonly IValidator<MoveLeadRequest> _moveValidator;
    private readonly IValidator<UpdateQuoteRequest> _quoteValidator;
    private readonly IValidator<AddLeadEventRequest> _eventValidator;

    public LeadService(
        ILeadRepository leads,
        IAccountRepository accounts,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<CreateLeadRequest> createValidator,
        IValidator<MoveLeadRequest> moveValidator,
        IValidator<UpdateQuoteRequest> quoteValidator,
        IValidator<AddLeadEventRequest> eventValidator)
    {
        _leads = leads;
        _accounts = accounts;
        _currentUser = currentUser;
        _clock = clock;
        _createValidator = createValidator;
        _moveValidator = moveValidator;
        _quoteValidator = quoteValidator;
        _eventValidator = eventValidator;
    }

    // ------------------------------------------------------------------ Reading

    public async Task<Result<LeadListDto>> ListAsync(LeadQuery query, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        query ??= new LeadQuery();
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        var family = CrmFamilies.Contains(query.Exam) ? query.Exam : null;
        var source = LeadSources.IsValid(query.Source) ? query.Source : null;

        var records = await _leads.ListAsync(
            tenantId,
            new LeadFilter(search, PhoneNumbers.SearchDigits(search), query.CounsellorId, family, source),
            cancellationToken);

        // "Due" means a follow-up today or earlier, by the Indian calendar.
        var endOfToday = IndiaTime.StartOf(IndiaTime.Today(_clock.UtcNow).AddDays(1));
        bool IsDue(LeadRecord lead) => lead.NextFollowUpAt is { } next && next < endOfToday;

        var followUpDue = records.Count(IsDue);
        var shown = (query.FollowUpDue == true ? records.Where(IsDue) : records)
            .OrderBy(lead => lead.NextFollowUpAt is null ? 1 : 0)
            .ThenBy(lead => lead.NextFollowUpAt)
            .ThenByDescending(lead => lead.CreatedAt)
            .ToList();

        var byStage = LeadStages.All.ToDictionary(stage => stage, stage => shown.Count(lead => lead.Stage == stage));
        var open = shown.Where(lead => LeadStages.IsOpen(lead.Stage)).ToList();

        return new LeadListDto
        {
            Items = shown.Select(lead => lead.ToSummaryDto()).ToList(),
            Counts = new LeadCountsDto
            {
                ByStage = byStage,
                Open = open.Count,
                PotentialFees = open.Sum(lead => FeeMath.Payable(lead.CourseFee, lead.ScholarshipPercent)),
                FollowUpDue = followUpDue,
            },
        };
    }

    public async Task<Result<LeadDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var lead = await _leads.GetAsync(tenantId, id, cancellationToken);
        return lead is null ? Errors.LeadNotFound : await DetailAsync(tenantId, lead, cancellationToken);
    }

    public async Task<Result<RevealPhoneDto>> RevealPhoneAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        var phone = await _leads.RevealPhoneAsync(tenantId, id, userId, cancellationToken);
        return phone is null ? Errors.LeadNotFound : new RevealPhoneDto { Phone = phone };
    }

    public async Task<Result<IReadOnlyList<LeadEventDto>>> ListEventsAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        if (await _leads.GetAsync(tenantId, id, cancellationToken) is null)
        {
            return Errors.LeadNotFound;
        }

        var events = await _leads.ListEventsAsync(tenantId, id, cancellationToken);
        IReadOnlyList<LeadEventDto> items = events.Select(item => item.ToDto()).ToList();
        return Result<IReadOnlyList<LeadEventDto>>.Success(items);
    }

    public async Task<Result<IReadOnlyList<CounsellorDto>>> ListCounsellorsAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var people = await _leads.ListCounsellorsAsync(tenantId, cancellationToken);
        IReadOnlyList<CounsellorDto> items = people.Select(person => new CounsellorDto { Id = person.Id, Name = person.FullName }).ToList();
        return Result<IReadOnlyList<CounsellorDto>>.Success(items);
    }

    // ------------------------------------------------------------------ Writing

    public async Task<Result<LeadDetailDto>> CreateAsync(CreateLeadRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new CreateLeadRequest()) with
        {
            Name = (request?.Name ?? string.Empty).Trim(),
            Phone = (request?.Phone ?? string.Empty).Trim(),
            Email = request?.Email?.Trim(),
            City = request?.City?.Trim(),
            ParentName = request?.ParentName?.Trim(),
            ProgramId = (request?.ProgramId ?? string.Empty).Trim().ToLowerInvariant(),
            Level = (request?.Level ?? string.Empty).Trim(),
            Source = (request?.Source ?? string.Empty).Trim(),
            ReferredBy = request?.ReferredBy?.Trim(),
            PreferredBatch = request?.PreferredBatch?.Trim(),
        };

        if (await _createValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        DateTimeOffset? followUpAt = null;
        if (!string.IsNullOrWhiteSpace(request.FollowUpAt))
        {
            IndiaTime.TryParseDateTime(request.FollowUpAt, out var parsed);
            if (parsed < _clock.UtcNow - Grace)
            {
                return Errors.ValidationField("followUpAt", "Choose a time that has not passed.");
            }

            followUpAt = parsed;
        }

        PhoneNumbers.TryNormalize(request.Phone, out var phone);
        string? email = null;
        string? emailKey = null;
        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            EmailNormalizer.TryNormalize(request.Email, out var normalizedEmail, out var normalizedKey);
            email = normalizedEmail;
            emailKey = normalizedKey;
        }

        var terms = FeeMath.DefaultTerms(FeeMath.Payable(request.CourseFee, 0m));
        var actorName = await ActorNames.GetAsync(_accounts, userId, cancellationToken);
        var write = new LeadWrite(
            Guid.CreateVersion7(),
            userId,
            actorName,
            request.Name,
            phone,
            email,
            emailKey,
            request.City ?? string.Empty,
            NullIfEmpty(request.ParentName),
            request.ProgramId,
            LeadExams.RunsEveryYear(request.ProgramId) ? request.TargetYear : null,
            request.Level,
            request.Source,
            request.Source == LeadSources.Referral ? NullIfEmpty(request.ReferredBy) : null,
            NullIfEmpty(request.PreferredBatch),
            request.CounsellorId,
            request.CourseFee,
            terms.AdmissionPayment,
            terms.InstalmentCount,
            request.WhatsappOptIn,
            followUpAt);

        var created = await _leads.CreateAsync(tenantId, write, cancellationToken);
        switch (created.Code)
        {
            case "ok":
                break;
            case "duplicate_phone":
                return Errors.LeadPhoneTaken(created.OtherName ?? "another lead");
            case "unknown_exam":
                return Errors.ValidationField("programId", "Choose the exam.");
            case "counsellor_not_found":
                return Errors.ValidationField("counsellorId", "Choose who will look after this lead.");
            default:
                throw new InvalidOperationException($"fn_leads_create answered '{created.Code}'.");
        }

        var lead = await _leads.GetAsync(tenantId, write.Id, cancellationToken);
        return lead is null ? Errors.LeadNotFound : await DetailAsync(tenantId, lead, cancellationToken);
    }

    public async Task<Result<LeadSummaryDto>> MoveAsync(Guid id, MoveLeadRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new MoveLeadRequest()) with
        {
            Stage = (request?.Stage ?? string.Empty).Trim(),
            LostReason = request?.LostReason?.Trim(),
            LostNote = request?.LostNote?.Trim(),
        };

        if (await _moveValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var actorName = await ActorNames.GetAsync(_accounts, userId, cancellationToken);

        if (request.Stage == LeadStages.Admitted)
        {
            var admitted = await AdmitAsync(tenantId, userId, actorName, id, request.BatchId, cancellationToken);
            if (admitted.IsFailure)
            {
                return admitted.Error;
            }
        }
        else
        {
            var code = await _leads.MoveAsync(
                tenantId,
                id,
                userId,
                actorName,
                request.Stage,
                request.Stage == LeadStages.Lost ? request.LostReason : null,
                request.Stage == LeadStages.Lost ? NullIfEmpty(request.LostNote) : null,
                cancellationToken);

            switch (code)
            {
                case "ok":
                    break;
                case "not_found":
                    return Errors.LeadNotFound;
                case "already_admitted":
                    return Errors.AlreadyAdmitted;
                default:
                    throw new InvalidOperationException($"fn_leads_move answered '{code}'.");
            }
        }

        var lead = await _leads.GetAsync(tenantId, id, cancellationToken);
        return lead is null ? Errors.LeadNotFound : lead.ToSummaryDto();
    }

    public async Task<Result<LeadDetailDto>> UpdateQuoteAsync(Guid id, UpdateQuoteRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request ??= new UpdateQuoteRequest();
        if (await _quoteValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var payable = FeeMath.Payable(request.CourseFee, request.ScholarshipPercent);
        var admissionPayment = request.InstalmentCount == 1 ? payable : request.AdmissionPayment;
        var actorName = await ActorNames.GetAsync(_accounts, userId, cancellationToken);

        var code = await _leads.UpdateQuoteAsync(
            tenantId, id, userId, actorName, request.CourseFee, request.ScholarshipPercent, admissionPayment, request.InstalmentCount, payable, cancellationToken);

        switch (code)
        {
            case "ok":
                break;
            case "not_found":
                return Errors.LeadNotFound;
            case "already_admitted":
                return Errors.AlreadyAdmitted;
            default:
                throw new InvalidOperationException($"fn_leads_update_quote answered '{code}'.");
        }

        var lead = await _leads.GetAsync(tenantId, id, cancellationToken);
        return lead is null ? Errors.LeadNotFound : await DetailAsync(tenantId, lead, cancellationToken);
    }

    public async Task<Result<LeadEventDto>> AddEventAsync(Guid id, AddLeadEventRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new AddLeadEventRequest()) with
        {
            Kind = (request?.Kind ?? string.Empty).Trim(),
            Text = (request?.Text ?? string.Empty).Trim(),
        };

        if (await _eventValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var details = request.Kind == LeadEventCodes.Call
            ? new Dictionary<string, object> { ["outcome"] = request.Outcome!, ["minutes"] = request.Minutes ?? 0 }
            : new Dictionary<string, object>();

        var actorName = await ActorNames.GetAsync(_accounts, userId, cancellationToken);
        var saved = await _leads.AddEventAsync(tenantId, id, userId, actorName, request.Kind, CrmMappers.ToParamsJson(details), request.Text, cancellationToken);
        return saved is null ? Errors.LeadNotFound : saved.ToDto();
    }

    // ------------------------------------------------------------------ Helpers

    private async Task<Result> AdmitAsync(Guid tenantId, Guid userId, string actorName, Guid id, Guid? batchId, CancellationToken cancellationToken)
    {
        var lead = await _leads.GetAsync(tenantId, id, cancellationToken);
        if (lead is null)
        {
            return Errors.LeadNotFound;
        }

        if (lead.Stage == LeadStages.Admitted)
        {
            return Errors.AlreadyAdmitted;
        }

        var today = IndiaTime.Today(_clock.UtcNow);
        var payable = FeeMath.Payable(lead.CourseFee, lead.ScholarshipPercent);
        var plan = FeeMath.AdmissionPlan(payable, lead.AdmissionPayment, lead.InstalmentCount, today)
            .Select(part => new AdmissionInstalment(part.No, part.Amount, part.DueOn!.Value))
            .ToList();

        var admitted = await _leads.AdmitAsync(tenantId, id, userId, actorName, Guid.CreateVersion7(), batchId, plan, cancellationToken);
        return admitted.Code switch
        {
            "ok" => Result.Success(),
            "not_found" => Errors.LeadNotFound,
            "already_admitted" => Errors.AlreadyAdmitted,
            "no_email" => Errors.LeadNeedsEmail,
            "email_taken" => Errors.LeadEmailTaken,
            "has_plan" => Errors.StudentHasFeePlan,
            "schedule_mismatch" => Errors.QuoteDoesNotAddUp,
            "batch_not_found" => Errors.BatchNotFound,
            "batch_full" => Errors.BatchFull,
            _ => throw new InvalidOperationException($"fn_leads_admit answered '{admitted.Code}'."),
        };
    }

    private async Task<LeadDetailDto> DetailAsync(Guid tenantId, LeadRecord lead, CancellationToken cancellationToken)
    {
        FollowUpRecord? next = null;
        if (LeadStages.IsOpen(lead.Stage))
        {
            var open = await _leads.ListFollowUpsAsync(tenantId, new FollowUpFilter(null, lead.Id, true, null, null, null, null), cancellationToken);
            next = open.FirstOrDefault();
        }

        return lead.ToDetailDto(next, IndiaTime.Today(_clock.UtcNow));
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static class CrmFamilies
    {
        public static bool Contains(string? family) => family is "jee" or "neet" or "upsc" or "ssc" or "banking";
    }
}
