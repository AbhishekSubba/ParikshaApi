using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Platform;

namespace Pariksha.Application.Services;

public sealed class PlatformAdminService : IPlatformAdminService
{
    private const int MaxSearchLength = 200;

    private readonly IPlatformAdminRepository _items;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;

    public PlatformAdminService(IPlatformAdminRepository items, ICurrentUser currentUser, IClock clock)
    {
        _items = items;
        _currentUser = currentUser;
        _clock = clock;
    }

    public async Task<Result<PlatformOverviewDto>> GetOverviewAsync(CancellationToken cancellationToken)
    {
        if (Check(out var tenantId) is { } refused)
        {
            return refused;
        }

        var row = await _items.GetOverviewAsync(tenantId, _clock.UtcNow, cancellationToken);
        return new PlatformOverviewDto
        {
            Admins = row.Admins,
            Teachers = row.Teachers,
            Counsellors = row.Counsellors,
            Accounts = row.Accounts,
            Students = row.Students,
            StudentsThisWeek = row.StudentsThisWeek,
            GuestsThisWeek = row.GuestsThisWeek,
            TestSeries = row.TestSeries,
            PreviousYearSeries = row.PreviousYearSeries,
            TestsDraft = row.TestsDraft,
            TestsToCheck = row.TestsToCheck,
            TestsApproved = row.TestsApproved,
            TestsScheduled = row.TestsScheduled,
            TestsLive = row.TestsLive,
            Questions = row.Questions,
            AttemptsThisWeek = row.AttemptsThisWeek,
            OpenLeads = row.OpenLeads,
            TeacherApplications = row.TeacherApplications,
        };
    }

    public async Task<Result<PagedResult<PlatformItemDto>>> ListAsync(string kind, PlatformItemsQuery query, CancellationToken cancellationToken)
    {
        if (Check(out var tenantId) is { } refused)
        {
            return refused;
        }

        if (!PlatformKinds.IsValid(kind))
        {
            return UnknownKind();
        }

        query ??= new PlatformItemsQuery();
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();
        if (search?.Length > MaxSearchLength)
        {
            return Errors.ValidationField("search", "The search is too long.");
        }

        var (page, pageSize, offset) = Paging.Normalize(query.Page, query.PageSize);
        var rows = await _items.ListAsync(tenantId, kind, search, query.Deleted, offset, pageSize, cancellationToken);
        var isPeople = kind == "people";

        return new PagedResult<PlatformItemDto>(
            rows.Select(row => new PlatformItemDto
            {
                Id = row.Id,
                Title = row.Title,
                Detail = row.Detail,
                Tag = isPeople ? ClientRoles.ToClient(row.Tag) : row.Tag,
                CreatedAt = row.CreatedAt,
                DeletedAt = row.DeletedAt,
                CanDelete = !(isPeople && row.Tag == Roles.SuperAdmin),
            }).ToList(),
            rows.Count > 0 ? rows[0].TotalCount : 0,
            page,
            pageSize);
    }

    public async Task<Result> DeleteAsync(string kind, Guid id, CancellationToken cancellationToken)
    {
        if (Check(out var tenantId) is { } refused)
        {
            return refused;
        }

        return Outcome(await _items.DeleteAsync(tenantId, kind, id, _clock.UtcNow, cancellationToken));
    }

    public async Task<Result> RestoreAsync(string kind, Guid id, CancellationToken cancellationToken)
    {
        if (Check(out var tenantId) is { } refused)
        {
            return refused;
        }

        return Outcome(await _items.RestoreAsync(tenantId, kind, id, cancellationToken));
    }

    /// <summary>The controller lets only the SuperAdmin in. This is the same rule again, so no other caller can get round it.</summary>
    private Error? Check(out Guid tenantId)
    {
        tenantId = _currentUser.TenantId ?? Guid.Empty;
        if (_currentUser.Role != Roles.SuperAdmin)
        {
            return Errors.Forbidden;
        }

        return tenantId == Guid.Empty ? Errors.TenantRequired : null;
    }

    private static Error UnknownKind() => Errors.ValidationField("kind", $"Use one of: {string.Join(", ", PlatformKinds.All)}.");

    private static Result Outcome(string code) => code switch
    {
        "ok" => Result.Success(),
        "not_found" => Errors.ItemNotFound,
        "protected" => Errors.ItemProtected,
        "conflict" => Errors.RestoreConflict,
        "unknown_kind" => UnknownKind(),
        _ => throw new InvalidOperationException($"The database gave an unexpected answer: '{code}'."),
    };
}
