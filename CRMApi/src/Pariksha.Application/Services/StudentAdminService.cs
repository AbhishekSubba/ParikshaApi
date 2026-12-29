using System.Globalization;
using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Imports;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Crm;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Services;

public sealed class StudentAdminService : IStudentAdminService
{
    private static readonly string[] SortKeys = ["name", "city", "testsTaken", "avgPercentile", "lastActiveAt"];

    private readonly IStudentAdminRepository _students;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<AddStudentRequest> _addValidator;

    public StudentAdminService(
        IStudentAdminRepository students,
        ICurrentUser currentUser,
        IValidator<AddStudentRequest> addValidator)
    {
        _students = students;
        _currentUser = currentUser;
        _addValidator = addValidator;
    }

    public async Task<Result<StudentPageDto>> ListAsync(StudentQuery query, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var (page, pageSize, offset) = Paging.Normalize(query?.Page, query?.PageSize);
        var rows = await _students.ListAsync(tenantId, ToFilter(query, offset, pageSize), cancellationToken);
        var totals = await _students.GetTotalsAsync(tenantId, cancellationToken);
        var cities = await _students.ListCitiesAsync(tenantId, cancellationToken);

        return new StudentPageDto
        {
            Items = rows.Select(row => row.ToDto()).ToList(),
            Total = rows.Count > 0 ? rows[0].Total : 0,
            Page = page,
            PageSize = pageSize,
            Totals = new StudentTotalsDto { Students = totals.Students, ActiveLast7Days = totals.ActiveLast7Days },
            Cities = cities,
        };
    }

    public async Task<Result<string>> ExportAsync(StudentQuery query, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var rows = await _students.ListAsync(tenantId, ToFilter(query, 0, null), cancellationToken);

        var lines = new List<IReadOnlyList<string>>
        {
            new[] { "Name", "Email", "Phone", "City", "Batch", "Series", "Tests taken", "Average percentile", "Last active", "Status" },
        };
        lines.AddRange(rows.Select(row => (IReadOnlyList<string>)new[]
        {
            row.FullName,
            row.Email,
            row.Phone ?? string.Empty,
            row.City ?? string.Empty,
            row.BatchName ?? string.Empty,
            string.Join("; ", row.SeriesNames),
            row.TestsTaken.ToString(CultureInfo.InvariantCulture),
            row.AvgPercentile?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty,
            row.LastActiveAt is { } active ? IndiaTime.Today(active).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : string.Empty,
            row.Status,
        }));

        return CsvFormat.Write(lines);
    }

    public async Task<Result<StudentDto>> AddAsync(AddStudentRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId || _currentUser.UserId is not { } userId)
        {
            return Errors.TenantRequired;
        }

        request = (request ?? new AddStudentRequest()) with
        {
            Name = (request?.Name ?? string.Empty).Trim(),
            Email = (request?.Email ?? string.Empty).Trim(),
            Phone = request?.Phone,
            City = request?.City?.Trim(),
            SeriesIds = (request?.SeriesIds ?? []).Distinct().ToList(),
        };

        if (await _addValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        EmailNormalizer.TryNormalize(request.Email, out var email, out var emailKey);
        string? phone = null;
        if (!string.IsNullOrWhiteSpace(request.Phone))
        {
            PhoneNumbers.TryNormalize(request.Phone, out var normalized);
            phone = normalized;
        }

        var write = new StudentWrite(
            Guid.CreateVersion7(),
            email,
            emailKey,
            request.Name,
            phone,
            string.IsNullOrWhiteSpace(request.City) ? null : request.City,
            request.BatchId,
            request.SeriesIds);

        var code = await _students.AddAsync(tenantId, userId, write, cancellationToken);
        switch (code)
        {
            case "ok":
                break;
            case "duplicate_email":
                return Errors.ValidationField("email", "A student with this email is already on the list.");
            case "batch_not_found":
                return Errors.BatchNotFound;
            case "batch_full":
                return Errors.BatchFull;
            case "series_not_found":
                return Errors.ValidationField("seriesIds", "One of the series was not found. It may have been removed.");
            default:
                throw new InvalidOperationException($"fn_students_add answered '{code}'.");
        }

        // The batch, the series and the status are worked out by the database. Read the row back so the screen shows what is stored.
        var created = await _students.ListAsync(
            tenantId,
            new StudentFilter(null, null, null, null, email, "name", false, 0, 5),
            cancellationToken);
        var row = created.FirstOrDefault(item => item.Id == write.Id);
        if (row is null)
        {
            throw new InvalidOperationException("The student that was just added could not be read back.");
        }

        return row.ToDto();
    }

    private static StudentFilter ToFilter(StudentQuery? query, int offset, int? limit)
    {
        query ??= new StudentQuery();
        var sort = SortKeys.FirstOrDefault(key => string.Equals(key, query.Sort, StringComparison.OrdinalIgnoreCase)) ?? "name";
        return new StudentFilter(
            query.BatchId,
            query.SeriesId,
            string.IsNullOrWhiteSpace(query.City) ? null : query.City.Trim(),
            query.Status is "active" or "invited" or "inactive" ? query.Status : null,
            string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            sort,
            string.Equals(query.Order, "desc", StringComparison.OrdinalIgnoreCase),
            offset,
            limit);
    }
}
