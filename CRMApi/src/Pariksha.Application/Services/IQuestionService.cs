using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

public interface IQuestionService
{
    Task<Result<QuestionBankPageDto>> ListAsync(QuestionQuery query, CancellationToken cancellationToken);

    Task<Result<QuestionDetailDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<QuestionDetailDto>> CreateAsync(SaveQuestionRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Saves changes. When students have already attempted a test that uses the question and the change would
    /// alter how it is marked, a new question is made instead and the old one is archived. The result then has
    /// a different id and <c>Replaces</c> is set.
    /// </summary>
    Task<Result<QuestionDetailDto>> UpdateAsync(Guid id, SaveQuestionRequest request, CancellationToken cancellationToken);

    Task<Result<BulkQuestionResultDto>> BulkAsync(BulkQuestionRequest request, CancellationToken cancellationToken);
}
