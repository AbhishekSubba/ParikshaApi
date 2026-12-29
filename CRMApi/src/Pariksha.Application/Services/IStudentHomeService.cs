using Pariksha.Application.Common;
using Pariksha.Application.Dtos;

namespace Pariksha.Application.Services;

/// <summary>What the signed-in student's own screens read and change. Everything here is about the current student only.</summary>
public interface IStudentHomeService
{
    Task<Result<StudentDashboardDto>> GetDashboardAsync(CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<EnrolledSeriesDto>>> ListSeriesAsync(CancellationToken cancellationToken);

    /// <summary>The tests of a series the student holds. 404 SERIES_NOT_FOUND when the student does not hold it.</summary>
    Task<Result<IReadOnlyList<StudentTestDto>>> ListSeriesTestsAsync(Guid seriesId, CancellationToken cancellationToken);

    /// <summary>The tests the student has finished, newest first.</summary>
    Task<Result<IReadOnlyList<StudentTestDto>>> ListCompletedTestsAsync(CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<BookmarkDto>>> ListBookmarksAsync(CancellationToken cancellationToken);

    /// <summary>Saves a question of a submitted attempt. Saving it again returns the same bookmark. 404 RESULT_NOT_FOUND or QUESTION_NOT_IN_ATTEMPT, 403 ANSWERS_HIDDEN.</summary>
    Task<Result<BookmarkDto>> AddBookmarkAsync(AddBookmarkRequest request, CancellationToken cancellationToken);

    /// <summary>Removing a bookmark that is not there is not an error.</summary>
    Task<Result> RemoveBookmarkAsync(Guid bookmarkId, CancellationToken cancellationToken);

    Task<Result<StudentProfileDto>> GetProfileAsync(CancellationToken cancellationToken);

    Task<Result<StudentPreferencesDto>> UpdatePreferencesAsync(UpdatePreferencesRequest request, CancellationToken cancellationToken);
}
