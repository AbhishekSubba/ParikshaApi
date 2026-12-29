using Mapster;
using Pariksha.Application.Dtos;
using Pariksha.Domain.Content;
using Pariksha.Domain.Identity;
using Pariksha.Domain.Tenancy;

namespace Pariksha.Application.Mapping;

/// <summary>
/// Mapster rules for turning domain objects into the DTOs the React app reads.
/// Property names that match are copied without a rule. Only the differences are written here.
/// </summary>
public static class MappingConfig
{
    private static readonly object Gate = new();
    private static bool _registered;

    /// <summary>Safe to call more than once. The API calls it at start, tests call it before mapping.</summary>
    public static void Register()
    {
        lock (Gate)
        {
            if (_registered)
            {
                return;
            }

            var config = TypeAdapterConfig.GlobalSettings;

            config.NewConfig<UserAccount, UserDto>()
                .Map(dto => dto.Name, account => account.FullName)
                .Map(dto => dto.Role, account => ClientRoles.ToClient(account.Role))
                .Map(dto => dto.RoleLabel, account => ClientRoles.Label(account.Role, account.Area))
                .Map(dto => dto.BatchName, account => (string?)null);

            config.NewConfig<StaffMember, StaffMemberDto>()
                .Map(dto => dto.Name, staff => staff.FullName)
                .Map(dto => dto.Role, staff => ClientRoles.ToClient(staff.Role))
                .Map(dto => dto.LastActiveAt, staff => staff.LastLoginAt)
                .Map(dto => dto.IsYou, staff => false);

            config.NewConfig<ImportErrorRecord, ImportRowErrorDto>()
                .Map(dto => dto.Row, error => error.RowNumber)
                .Map(dto => dto.Column, error => error.ColumnName);

            config.NewConfig<TeacherSubjectRecord, TeacherSubjectDto>()
                .Map(dto => dto.Id, subject => subject.SubjectId)
                .Map(dto => dto.Exam, subject => subject.Family);

            config.NewConfig<Tenant, InstituteDto>();
            config.NewConfig<Tenant, PublicInstituteDto>();

            _registered = true;
        }
    }
}
