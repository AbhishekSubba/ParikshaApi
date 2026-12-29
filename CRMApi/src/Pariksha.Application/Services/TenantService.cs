using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Services;

public sealed class TenantService : ITenantService
{
    private const int MaxPageSize = 100;

    private readonly ITenantRepository _tenants;
    private readonly IClock _clock;
    private readonly IValidator<CreateTenantRequest> _createValidator;
    private readonly IValidator<UpdateTenantRequest> _updateValidator;

    public TenantService(
        ITenantRepository tenants,
        IClock clock,
        IValidator<CreateTenantRequest> createValidator,
        IValidator<UpdateTenantRequest> updateValidator)
    {
        _tenants = tenants;
        _clock = clock;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<Result<PagedResult<InstituteDto>>> ListAsync(
        string? search,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (status is not null && !TenantStatuses.IsKnown(status))
        {
            return Errors.ValidationField("status", "Choose trial, active or suspended.");
        }

        var safePage = Math.Max(page, 1);
        var safeSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        var result = await _tenants.ListAsync(new TenantListQuery(term, status, safePage, safeSize), cancellationToken);
        var items = result.Items.Select(tenant => tenant.ToDto()).ToList();
        return new PagedResult<InstituteDto>(items, result.Total, result.Page, result.PageSize);
    }

    public async Task<Result<InstituteDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var tenant = await _tenants.GetAsync(id, cancellationToken);
        return tenant is null ? Errors.InstituteNotFound : tenant.ToDto();
    }

    public async Task<Result<InstituteDto>> CreateAsync(CreateTenantRequest request, CancellationToken cancellationToken)
    {
        var invalid = await _createValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        // The validator already proved the admin email is well formed.
        EmailNormalizer.TryNormalize(request.AdminEmail, out var adminEmail, out var adminEmailKey);

        var now = _clock.UtcNow;
        var onTrial = request.TrialDays > 0;

        var created = await _tenants.CreateAsync(
            new NewTenant(
                Id: Guid.CreateVersion7(),
                Slug: request.Slug,
                Name: request.Name.Trim(),
                LegalName: request.LegalName.Trim(),
                Status: onTrial ? TenantStatuses.Trial : TenantStatuses.Active,
                Plan: request.Plan.Trim(),
                ContactEmail: request.ContactEmail.Trim(),
                ContactPhone: Clean(request.ContactPhone),
                AddressLine1: request.AddressLine1.Trim(),
                AddressLine2: Clean(request.AddressLine2),
                City: request.City.Trim(),
                StateCode: request.StateCode,
                Pincode: request.Pincode,
                GstRegistered: request.GstRegistered,
                Gstin: Clean(request.Gstin),
                TrialEndsAt: onTrial ? now.AddDays(request.TrialDays) : null,
                AdminUserId: Guid.CreateVersion7(),
                AdminEmail: adminEmail,
                AdminEmailKey: adminEmailKey,
                AdminName: request.AdminName.Trim()),
            cancellationToken);

        return created.IsSuccess ? created.Value.ToDto() : created.Error;
    }

    public async Task<Result<InstituteDto>> UpdateAsync(Guid id, UpdateTenantRequest request, CancellationToken cancellationToken)
    {
        var invalid = await _updateValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var updated = await _tenants.UpdatePlatformAsync(id, request.Plan.Trim(), request.Status, request.TrialEndsAt, cancellationToken);
        return updated is null ? Errors.InstituteNotFound : updated.ToDto();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
