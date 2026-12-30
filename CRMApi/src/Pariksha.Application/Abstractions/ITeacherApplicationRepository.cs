using Pariksha.Domain.Teaching;

namespace Pariksha.Application.Abstractions;

public sealed record NewTeacherApplication(
    Guid Id, string Qualification, string Subjects, string Experience, string? Phone, string FileName, string ContentType, byte[] Content);

public interface ITeacherApplicationRepository
{
    /// <summary>ok, not_allowed or already_pending. The person becomes an Applicant in the same step.</summary>
    Task<string> SubmitAsync(Guid tenantId, Guid userId, NewTeacherApplication application, CancellationToken cancellationToken);

    Task<MyApplicationRecord?> GetMineAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ApplicationRecord>> ListAsync(Guid tenantId, string? status, CancellationToken cancellationToken);

    Task<DocumentRecord?> GetDocumentAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>ok, not_found or already_decided.</summary>
    Task<string> DecideAsync(Guid tenantId, Guid actorId, Guid id, bool approve, string? note, IReadOnlyCollection<Guid> subjectIds, DateTimeOffset now, CancellationToken cancellationToken);
}
