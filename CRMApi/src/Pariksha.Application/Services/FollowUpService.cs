using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;

namespace Pariksha.Application.Services;

public sealed class FollowUpService : IFollowUpService
{
    /// <summary>A follow-up may be booked for a time that passed a moment ago: the form was open for a while.</summary>
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(5);

    private readonly ILeadRepository _leads;
    private readonly IAccountRepository _accounts;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<ScheduleFollowUpRequest> _validator;

    public FollowUpService(
        ILeadRepository leads,
        IAccountRepository accounts,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<ScheduleFollowUpRequest> validator)
    {
        _leads = leads;
        _accounts = accounts;
        _currentUser = currentUser;
        _clock = clock;
        _validator = validator;
    }

    public async Task<Result<FollowUpBoardDto>> GetBoardAsync(FollowUpQuery query, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        query ??= new FollowUpQuery();
        var today = IndiaTime.Today(_clock.UtcNow);
        var weekStart = IndiaTime.WeekStart(query.WeekStart ?? today);
        var weekEnd = weekStart.AddDays(6);

        var week = await _leads.ListFollowUpsAsync(
            tenantId,
            new FollowUpFilter(null, null, false, IndiaTime.StartOf(weekStart), IndiaTime.StartOf(weekEnd.AddDays(1)), null, query.CounsellorId),
            cancellationToken);

        var needAttention = await _leads.ListFollowUpsAsync(
            tenantId,
            new FollowUpFilter(null, null, true, null, null, IndiaTime.StartOf(today.AddDays(1)), query.CounsellorId),
            cancellationToken);

        var startOfToday = IndiaTime.StartOf(today);
        var overdue = needAttention.Where(item => item.DueAt < startOfToday).OrderBy(item => item.DueAt).ToList();
        var dueToday = needAttention.Where(item => item.DueAt >= startOfToday).OrderBy(item => item.DueAt).ToList();

        return new FollowUpBoardDto
        {
            WeekStart = weekStart,
            WeekEnd = weekEnd,
            Week = week.OrderBy(item => item.DueAt).Select(item => item.ToDto()).ToList(),
            Attention = overdue.Concat(dueToday).Select(item => item.ToDto()).ToList(),
            Counts = new FollowUpCountsDto { Overdue = overdue.Count, DueToday = dueToday.Count, ThisWeek = week.Count },
        };
    }

    public async Task<Result<FollowUpDto>> ScheduleAsync(Guid leadId, ScheduleFollowUpRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new ScheduleFollowUpRequest()) with
        {
            Kind = (request?.Kind ?? string.Empty).Trim(),
            DueAt = (request?.DueAt ?? string.Empty).Trim(),
            Note = request?.Note?.Trim(),
        };

        if (await _validator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        IndiaTime.TryParseDateTime(request.DueAt, out var dueAt);
        if (dueAt < _clock.UtcNow - Grace)
        {
            return Errors.ValidationField("dueAt", "Choose a time that has not passed.");
        }

        var actorName = await ActorNames.GetAsync(_accounts, userId, cancellationToken);
        var scheduled = await _leads.ScheduleFollowUpAsync(tenantId, leadId, userId, actorName, request.Kind, dueAt, request.Note ?? string.Empty, cancellationToken);

        switch (scheduled.Code)
        {
            case "ok":
                break;
            case "lead_not_found":
                return Errors.LeadNotFound;
            case "lead_closed":
                return Errors.LeadClosed;
            default:
                throw new InvalidOperationException($"fn_follow_ups_schedule answered '{scheduled.Code}'.");
        }

        return await ReadAsync(tenantId, scheduled.Id!.Value, cancellationToken);
    }

    public async Task<Result<FollowUpDto>> CompleteAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        var actorName = await ActorNames.GetAsync(_accounts, userId, cancellationToken);
        if (!await _leads.CompleteFollowUpAsync(tenantId, id, userId, actorName, cancellationToken))
        {
            return Errors.FollowUpNotFound;
        }

        return await ReadAsync(tenantId, id, cancellationToken);
    }

    private async Task<Result<FollowUpDto>> ReadAsync(Guid tenantId, Guid id, CancellationToken cancellationToken)
    {
        var found = await _leads.ListFollowUpsAsync(tenantId, new FollowUpFilter(id, null, false, null, null, null, null), cancellationToken);
        var followUp = found.FirstOrDefault();
        return followUp is null ? Errors.FollowUpNotFound : followUp.ToDto();
    }
}
