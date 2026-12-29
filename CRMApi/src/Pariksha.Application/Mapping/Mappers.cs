using Mapster;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Mapping;

/// <summary>Small wrappers so services read as one clear line per mapping.</summary>
public static class Mappers
{
    public static UserDto ToDto(this UserAccount account)
    {
        MappingConfig.Register();
        return account.Adapt<UserDto>() with { TenantSlug = account.TenantSlug };
    }

    public static StaffMemberDto ToDto(this StaffMember staff, Guid? currentUserId)
    {
        MappingConfig.Register();
        return staff.Adapt<StaffMemberDto>() with { IsYou = currentUserId.HasValue && staff.Id == currentUserId.Value };
    }

    public static InstituteDto ToDto(this Tenant tenant)
    {
        MappingConfig.Register();
        return tenant.Adapt<InstituteDto>();
    }

    public static PublicInstituteDto ToPublicDto(this Tenant tenant)
    {
        MappingConfig.Register();
        return tenant.Adapt<PublicInstituteDto>();
    }
}
