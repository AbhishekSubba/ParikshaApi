namespace Pariksha.Application.Abstractions;

/// <summary>Which subjects the current person may add and change questions in.</summary>
public interface ISubjectAccess
{
    /// <summary>
    /// The subjects a teacher was limited to, or null when there is no limit. Only a teacher can be limited:
    /// an admin who used to be a teacher is not.
    /// </summary>
    Task<IReadOnlySet<Guid>?> GetAllowedAsync(Guid tenantId, CancellationToken cancellationToken);
}
