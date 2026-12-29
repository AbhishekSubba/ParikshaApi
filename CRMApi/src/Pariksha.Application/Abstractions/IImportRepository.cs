using Pariksha.Domain.Content;

namespace Pariksha.Application.Abstractions;

public sealed record NewImportJob(
    Guid Id,
    string Kind,
    string FileName,
    string SheetName,
    long SizeBytes,
    byte[] Content,
    int TotalRows,
    int ValidRows,
    int ErrorRows,
    int DuplicateRows,
    bool ErrorsTruncated,
    IReadOnlyList<ImportErrorRecord> Errors);

/// <summary>A checked question that is ready to be saved as a draft.</summary>
public sealed record ImportQuestionRow(Guid Id, QuestionWrite Question);

/// <summary>A checked student that is ready to be saved. Id is the new account.</summary>
public sealed record ImportStudentRow(Guid Id, string Email, string EmailKey, string Name, string Phone, string City, Guid? BatchId);

/// <summary>A checked lead that is ready to be saved.</summary>
public sealed record ImportLeadRow(
    Guid Id,
    string Name,
    string Phone,
    string Email,
    string EmailKey,
    string City,
    string ParentName,
    string ExamCode,
    int? TargetYear,
    string Level,
    string Source,
    string ReferredBy,
    string PreferredBatch,
    Guid CounsellorId,
    decimal CourseFee,
    decimal AdmissionPayment,
    int InstalmentCount,
    bool WhatsappOptIn);

public interface IImportRepository
{
    /// <summary>Stores a checked sheet and its problems. It waits for confirmation for a day.</summary>
    Task CreateAsync(Guid tenantId, Guid userId, NewImportJob job, CancellationToken cancellationToken);

    /// <summary>Only the person who uploaded the sheet can read its job. Null otherwise.</summary>
    Task<ImportJobRecord?> GetAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ImportErrorRecord>> GetErrorsAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Takes a checked sheet for saving, once. Null when the job is unknown, belongs to someone else, was already
    /// used, or is more than a day old.
    /// </summary>
    Task<ClaimedImport?> ClaimAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task CancelAsync(Guid tenantId, Guid userId, Guid id, CancellationToken cancellationToken);

    Task FailAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>Saves the rows as drafts and closes the job, in one transaction. Returns how many were saved.</summary>
    Task<int> CommitQuestionsAsync(Guid tenantId, Guid userId, Guid jobId, IReadOnlyList<ImportQuestionRow> rows, CancellationToken cancellationToken);

    /// <summary>
    /// Saves the students and closes the job, in one transaction. Returns how many were saved, or -1 when a batch has no room for its
    /// new students, or -2 when one of the Gmail addresses already has an account. Nothing is saved in those two cases.
    /// </summary>
    Task<int> CommitStudentsAsync(Guid tenantId, Guid userId, Guid jobId, IReadOnlyList<ImportStudentRow> rows, CancellationToken cancellationToken);

    /// <summary>Saves the leads and closes the job, in one transaction. Returns how many were saved, or -2 when a phone number is already a lead.</summary>
    Task<int> CommitLeadsAsync(Guid tenantId, Guid userId, string userName, Guid jobId, IReadOnlyList<ImportLeadRow> rows, CancellationToken cancellationToken);
}
