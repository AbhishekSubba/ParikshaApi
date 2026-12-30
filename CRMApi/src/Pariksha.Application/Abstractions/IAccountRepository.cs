using Pariksha.Application.Common;
using Pariksha.Domain.Identity;

namespace Pariksha.Application.Abstractions;

public sealed record NewStudent(Guid Id, string Email, string EmailKey, string FullName, string? Phone, string? City);

public interface IAccountRepository
{
    /// <summary>Finds who is signing in, by Google subject first and then by email key.</summary>
    Task<UserAccount?> FindForLoginAsync(string emailKey, string? googleSubject, CancellationToken cancellationToken);

    /// <summary>True when this person had an account that was deleted.</summary>
    Task<bool> WasRemovedAsync(string emailKey, string? googleSubject, CancellationToken cancellationToken);

    Task<UserAccount?> GetAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Binds the Google subject, activates an invited user and stamps the last login.</summary>
    Task<Result> RecordLoginAsync(Guid userId, string googleSubject, string? avatarUrl, CancellationToken cancellationToken);

    Task<Result<Guid>> CreateSuperAdminAsync(Guid tenantId, Guid id, string email, string emailKey, string fullName, CancellationToken cancellationToken);

    Task<Result<Guid>> CreateStudentAsync(Guid tenantId, NewStudent student, CancellationToken cancellationToken);
}
