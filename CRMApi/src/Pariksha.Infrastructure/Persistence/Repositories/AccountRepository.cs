using Npgsql;
using Pariksha.Application.Abstractions;
using Pariksha.Application.Common;
using Pariksha.Domain.Identity;

namespace Pariksha.Infrastructure.Persistence.Repositories;

public sealed class AccountRepository : IAccountRepository
{
    private readonly IDbExecutor _db;

    public AccountRepository(IDbExecutor db)
    {
        _db = db;
    }

    // Sign-in finds the person before anything is known about them, so these are platform calls.

    public Task<UserAccount?> FindForLoginAsync(string emailKey, string? googleSubject, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<UserAccount>(
            DbScope.Platform,
            "fn_auth_find_login_account",
            new { emailKey, googleSubject },
            cancellationToken);

    // Platform scope, like the search above: nobody is signed in yet.
    public Task<bool> WasRemovedAsync(string emailKey, string? googleSubject, CancellationToken cancellationToken) =>
        _db.ScalarAsync<bool>(DbScope.Platform, "fn_auth_was_removed", new { emailKey, googleSubject }, cancellationToken);

    public Task<UserAccount?> GetAsync(Guid userId, CancellationToken cancellationToken) =>
        _db.QueryFirstOrDefaultAsync<UserAccount>(
            DbScope.Platform,
            "fn_auth_get_account",
            new { userId },
            cancellationToken);

    public async Task<Result> RecordLoginAsync(Guid userId, string googleSubject, string? avatarUrl, CancellationToken cancellationToken)
    {
        try
        {
            await _db.ExecuteAsync(
                DbScope.Platform,
                "sp_auth_record_login",
                new { userId, googleSubject, avatarUrl },
                cancellationToken);

            return Result.Success();
        }
        catch (PostgresException exception) when (PostgresErrors.IsUnique(exception, "ux_users_google_subject"))
        {
            // Another user already signed in with this Google account.
            return Errors.GoogleAccountMismatch;
        }
    }

    public async Task<Result<Guid>> CreateSuperAdminAsync(Guid tenantId, Guid id, string email, string emailKey, string fullName, CancellationToken cancellationToken)
    {
        try
        {
            var created = await _db.ScalarAsync<Guid>(
                DbScope.Platform,
                "fn_users_create_superadmin",
                new { tenantId, id, email, emailKey, fullName },
                cancellationToken);

            return created;
        }
        catch (PostgresException exception) when (PostgresErrors.IsUnique(exception, "ux_users_email_key"))
        {
            return Errors.EmailTaken;
        }
    }

    public async Task<Result<Guid>> CreateStudentAsync(Guid tenantId, NewStudent student, CancellationToken cancellationToken)
    {
        try
        {
            var created = await _db.ScalarAsync<Guid>(
                DbScope.ForTenant(tenantId),
                "fn_students_create",
                new
                {
                    tenantId,
                    id = student.Id,
                    email = student.Email,
                    emailKey = student.EmailKey,
                    fullName = student.FullName,
                    phone = student.Phone,
                    city = student.City,
                },
                cancellationToken);

            return created;
        }
        catch (PostgresException exception) when (PostgresErrors.IsUnique(exception, "ux_users_email_key"))
        {
            return Errors.EmailTaken;
        }
    }
}
