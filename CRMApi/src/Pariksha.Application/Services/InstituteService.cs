using FluentValidation;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Application.Dtos;
using Pariksha.Application.Mapping;
using Pariksha.Application.Validators;

namespace Pariksha.Application.Services;

public sealed class InstituteService : IInstituteService
{
    private readonly ITenantRepository _tenants;
    private readonly ITenantContext _tenantContext;
    private readonly ICurrentUser _currentUser;
    private readonly IValidator<UpdateInstituteRequest> _updateValidator;

    public InstituteService(
        ITenantRepository tenants,
        ITenantContext tenantContext,
        ICurrentUser currentUser,
        IValidator<UpdateInstituteRequest> updateValidator)
    {
        _tenants = tenants;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _updateValidator = updateValidator;
    }

    public async Task<Result<PublicInstituteDto>> GetPublicAsync(CancellationToken cancellationToken)
    {
        if (_tenantContext.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var tenant = await _tenants.GetAsync(tenantId, cancellationToken);
        return tenant is null ? Errors.InstituteNotFound : tenant.ToPublicDto();
    }

    public async Task<Result<InstituteDto>> GetCurrentAsync(CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var tenant = await _tenants.GetAsync(tenantId, cancellationToken);
        return tenant is null ? Errors.InstituteNotFound : tenant.ToDto();
    }

    public async Task<Result<InstituteDto>> UpdateCurrentAsync(UpdateInstituteRequest request, CancellationToken cancellationToken)
    {
        if (_currentUser.TenantId is not { } tenantId)
        {
            return Errors.TenantRequired;
        }

        var invalid = await _updateValidator.CheckAsync(request, cancellationToken);
        if (invalid is not null)
        {
            return invalid;
        }

        var profile = new TenantProfile(
            Name: request.Name.Trim(),
            LegalName: request.LegalName.Trim(),
            LogoUrl: Clean(request.LogoUrl),
            PrimaryColor: Clean(request.PrimaryColor),
            ContactEmail: request.ContactEmail.Trim(),
            ContactPhone: Clean(request.ContactPhone),
            AddressLine1: request.AddressLine1.Trim(),
            AddressLine2: Clean(request.AddressLine2),
            City: request.City.Trim(),
            StateCode: request.StateCode,
            Pincode: request.Pincode,
            GstRegistered: request.GstRegistered,
            Gstin: request.GstRegistered ? Clean(request.Gstin) : null,
            Timezone: request.Timezone,
            DefaultLanguage: request.DefaultLanguage);

        var updated = await _tenants.UpdateProfileAsync(tenantId, profile, cancellationToken);
        return updated is null ? Errors.InstituteNotFound : updated.ToDto();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
