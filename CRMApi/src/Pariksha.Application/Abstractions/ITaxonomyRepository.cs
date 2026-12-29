using Pariksha.Application.Common;
using Pariksha.Domain.Content;

namespace Pariksha.Application.Abstractions;

public interface ITaxonomyRepository
{
    /// <summary>Every subject with its topics, one row per topic, in display order.</summary>
    Task<IReadOnlyList<TaxonomyRow>> ListAsync(Guid tenantId, CancellationToken cancellationToken);

    /// <summary>Finds a subject and topic by name inside one exam group. Null when the subject does not exist.</summary>
    Task<ResolvedTaxonomy?> ResolveAsync(Guid tenantId, string family, string subject, string topic, CancellationToken cancellationToken);

    Task<SubjectRecord?> GetSubjectAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>The subject a topic belongs to, or null when the topic does not exist.</summary>
    Task<Guid?> GetSubjectIdOfTopicAsync(Guid tenantId, Guid topicId, CancellationToken cancellationToken);

    /// <summary>Fails with a validation error when the name already exists in that exam group.</summary>
    Task<Result<SubjectRecord>> CreateSubjectAsync(Guid tenantId, Guid id, string family, string name, CancellationToken cancellationToken);

    /// <summary>Fails with SUBJECT_NOT_FOUND or a validation error when the name is taken.</summary>
    Task<Result> RenameSubjectAsync(Guid tenantId, Guid id, string name, CancellationToken cancellationToken);

    /// <summary>Fails with SUBJECT_NOT_FOUND or TAXONOMY_IN_USE.</summary>
    Task<Result> RemoveSubjectAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>Fails with SUBJECT_NOT_FOUND or a validation error when the name is taken.</summary>
    Task<Result<TopicRecord>> CreateTopicAsync(Guid tenantId, Guid id, Guid subjectId, string name, CancellationToken cancellationToken);

    /// <summary>Fails with TOPIC_NOT_FOUND or a validation error when the name is taken.</summary>
    Task<Result> RenameTopicAsync(Guid tenantId, Guid id, string name, CancellationToken cancellationToken);

    /// <summary>Fails with TOPIC_NOT_FOUND or TAXONOMY_IN_USE.</summary>
    Task<Result> RemoveTopicAsync(Guid tenantId, Guid id, CancellationToken cancellationToken);

    /// <summary>Gives every institute that has no subjects the starting subjects and topics. Platform call.</summary>
    Task BackfillAsync(CancellationToken cancellationToken);
}
