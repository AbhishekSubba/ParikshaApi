using Npgsql;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Identity;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class StaffRepository : IStaffRepository
{
    private readonly IDbExecutor _db;

    public StaffRepository(IDbExecutor db)
    {
        _db = db;
    }

    public Task<IReadOnlyList<StaffMember>> ListAsync(Guid tenantId, CancellationToken cancellationToken) =>
        _db.QueryAsync<StaffMember>(
            DbScope.ForTenant(tenantId),
            "fn_staff_list",
            new { tenantId },
            cancellationToken);

    public Task<StaffMember?> GetAsync(Guid tenantId, Guid id, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<StaffMember>(
            DbScope.ForTenant(tenantId),
            "fn_staff_get",
            new { tenantId, id },
            cancellationToken);

    public async Task<Result<StaffMember>> CreateAsync(Guid tenantId, NewStaff staff, CancellationToken cancellationToken)
    {
        try
        {
            var created = await _db.QueryFirstOrDefaultAsync<StaffMember>(
                DbScope.ForTenant(tenantId),
                "fn_staff_create",
                new
                {
                    tenantId,
                    id = staff.Id,
                    email = staff.Email,
                    emailKey = staff.EmailKey,
                    fullName = staff.FullName,
                    role = staff.Role,
                    area = staff.Area,
                },
                cancellationToken);

            return created ?? throw new InvalidOperationException("fn_staff_create returned no row.");
        }
        catch (PostgresException exception) when (PostgresErrors.IsUnique(exception, "ux_users_email_key"))
        {
            return Errors.EmailTaken;
        }
    }

    public async Task<Result<StaffMember>> UpdateAsync(Guid tenantId, Guid id, string role, string area, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _db.QueryFirstOrDefaultAsync<StaffMember>(
                DbScope.ForTenant(tenantId),
                "fn_staff_update",
                new { tenantId, id, role, area },
                cancellationToken);

            if (updated is null)
            {
                return Errors.StaffNotFound;
            }

            return updated;
        }
        catch (PostgresException exception) when (PostgresErrors.IsLastAdmin(exception))
        {
            return Errors.LastAdmin;
        }
    }

    public async Task<Result> RemoveAsync(Guid tenantId, Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var removed = await _db.ScalarAsync<bool>(
                DbScope.ForTenant(tenantId),
                "fn_staff_remove",
                new { tenantId, id },
                cancellationToken);

            return removed ? Result.Success() : Errors.StaffNotFound;
        }
        catch (PostgresException exception) when (PostgresErrors.IsLastAdmin(exception))
        {
            return Errors.LastAdmin;
        }
    }
}
