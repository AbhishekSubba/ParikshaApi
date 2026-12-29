using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Services;

public sealed class BatchService : IBatchService
{
    private const int RecentStudents = 8;

    private readonly IBatchRepository _batches;
    private readonly ISubscriptionRepository _subscriptions;
    private readonly ICurrentUser _currentUser;
    private readonly IClock _clock;
    private readonly IValidator<CreateBatchRequest> _createValidator;
    private readonly IValidator<AddStudentsToBatchRequest> _addValidator;

    public BatchService(
        IBatchRepository batches,
        ISubscriptionRepository subscriptions,
        ICurrentUser currentUser,
        IClock clock,
        IValidator<CreateBatchRequest> createValidator,
        IValidator<AddStudentsToBatchRequest> addValidator)
    {
        _batches = batches;
        _subscriptions = subscriptions;
        _currentUser = currentUser;
        _clock = clock;
        _createValidator = createValidator;
        _addValidator = addValidator;
    }

    public async Task<Result<BatchListDto>> ListAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var batches = await _batches.ListAsync(tenantId, cancellationToken);
        return new BatchListDto
        {
            Items = batches.Select(batch => batch.ToDto()).ToList(),
            TotalStudents = batches.Sum(batch => batch.SeatsFilled),
        };
    }

    public async Task<Result<BatchDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var batch = await _batches.GetAsync(tenantId, id, cancellationToken);
        if (batch is null)
        {
            return Errors.BatchNotFound;
        }

        var series = await _batches.ListSeriesAsync(tenantId, [id], cancellationToken);
        var recent = await _batches.ListRecentStudentsAsync(tenantId, id, RecentStudents, cancellationToken);
        return batch.ToDetailDto(series, recent);
    }

    public async Task<Result<BatchDto>> CreateAsync(CreateBatchRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new CreateBatchRequest()) with
        {
            Name = (request?.Name ?? string.Empty).Trim(),
            Exam = (request?.Exam ?? string.Empty).Trim().ToLowerInvariant(),
            Schedule = (request?.Schedule ?? string.Empty).Trim(),
            TeacherName = (request?.TeacherName ?? string.Empty).Trim(),
            SeriesIds = (request?.SeriesIds ?? []).Distinct().ToList(),
        };

        if (await _createValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var write = new BatchWrite(
            Guid.CreateVersion7(),
            request.Name,
            request.Exam,
            request.Schedule,
            request.TeacherName,
            request.Seats,
            request.FeePerStudent,
            request.StartsOn ?? Domain.Crm.IndiaTime.Today(_clock.UtcNow),
            request.SeriesIds);

        var code = await _batches.CreateAsync(tenantId, userId, write, cancellationToken);
        switch (code)
        {
            case "ok":
                var created = await _batches.GetAsync(tenantId, write.Id, cancellationToken);
                return created is null ? Errors.BatchNotFound : created.ToDto();
            case "duplicate_name":
                return Errors.BatchNameTaken;
            case "series_not_found":
                return Errors.ValidationField("seriesIds", "One of the series was not found. It may have been removed.");
            default:
                throw new InvalidOperationException($"fn_batches_create answered '{code}'.");
        }
    }

    public async Task<Result<AddStudentsToBatchResult>> AddStudentsAsync(Guid id, AddStudentsToBatchRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new AddStudentsToBatchRequest()) with { Emails = (request?.Emails ?? []).Where(email => email is not null).ToList() };
        if (await _addValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var batch = await _batches.GetAsync(tenantId, id, cancellationToken);
        if (batch is null)
        {
            return Errors.BatchNotFound;
        }

        // Normalise each address the way sign-in does, drop repeats, and remember what the person typed for the answer.
        var wanted = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var raw in request.Emails)
        {
            if (EmailNormalizer.TryNormalize(raw, out var email, out var key))
            {
                wanted.TryAdd(key, email);
            }
        }

        var found = await _subscriptions.FindStudentsByEmailAsync(tenantId, wanted.Keys.ToList(), cancellationToken);
        var foundKeys = found.ToDictionary(student => student.EmailKey, student => student.Id, StringComparer.Ordinal);
        var notFound = wanted.Where(pair => !foundKeys.ContainsKey(pair.Key)).Select(pair => pair.Value).ToList();

        if (foundKeys.Count == 0)
        {
            return new AddStudentsToBatchResult { Added = 0, NotFound = notFound, AlreadyInBatch = [] };
        }

        var outcomes = await _batches.AddStudentsAsync(tenantId, userId, id, foundKeys.Values.ToList(), cancellationToken);
        if (outcomes.Any(outcome => outcome.Outcome == "batch_not_found"))
        {
            return Errors.BatchNotFound;
        }

        if (outcomes.Any(outcome => outcome.Outcome == "batch_full"))
        {
            return FullError(batch.Name, batch.Seats - batch.SeatsFilled, foundKeys.Count);
        }

        var already = outcomes.Where(outcome => outcome.Outcome == "already" && outcome.StudentId is not null)
            .Select(outcome => outcome.StudentId!.Value)
            .ToHashSet();
        var alreadyEmails = foundKeys.Where(pair => already.Contains(pair.Value)).Select(pair => wanted[pair.Key]).ToList();

        return new AddStudentsToBatchResult
        {
            Added = outcomes.Count(outcome => outcome.Outcome == "added"),
            NotFound = notFound,
            AlreadyInBatch = alreadyEmails,
        };
    }

    private static Error FullError(string name, int seatsLeft, int adding)
    {
        var message = seatsLeft <= 0
            ? $"{name} is full."
            : $"{name} has only {seatsLeft} {(seatsLeft == 1 ? "seat" : "seats")} left, and you are adding {adding}.";
        return new Error(Errors.BatchFull.Code, message, ErrorType.Conflict);
    }
}
