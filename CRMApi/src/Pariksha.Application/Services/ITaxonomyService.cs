using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>The exams, subjects and topics of an institute. They fill the filters and the pickers of the question bank.</summary>
public interface ITaxonomyService
{
    /// <summary>Names only. The same shape as the React app's TaxonomyExam list. All five exams are listed, with no subjects if there are none.</summary>
    Task<Result<IReadOnlyList<TaxonomyExamDto>>> ListAsync(CancellationToken cancellationToken);

    /// <summary>The same list with ids, for the screen that adds, renames and removes.</summary>
    Task<Result<IReadOnlyList<TaxonomyManageExamDto>>> ListForManagementAsync(CancellationToken cancellationToken);

    Task<Result<SubjectItemDto>> CreateSubjectAsync(CreateSubjectRequest request, CancellationToken cancellationToken);

    Task<Result> RenameSubjectAsync(Guid id, RenameRequest request, CancellationToken cancellationToken);

    /// <summary>Fails with TAXONOMY_IN_USE while questions still use the subject.</summary>
    Task<Result> RemoveSubjectAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<TopicItemDto>> CreateTopicAsync(Guid subjectId, CreateTopicRequest request, CancellationToken cancellationToken);

    Task<Result> RenameTopicAsync(Guid id, RenameRequest request, CancellationToken cancellationToken);

    /// <summary>Fails with TAXONOMY_IN_USE while questions still use the topic.</summary>
    Task<Result> RemoveTopicAsync(Guid id, CancellationToken cancellationToken);
}
