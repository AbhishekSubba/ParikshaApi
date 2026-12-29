import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getResult, reportQuestionIssue } from '@/api/result.api';
import { addBookmark, removeBookmark } from '@/api/student.api';
import { studentKeys } from '@/features/student/queries';
import type { Bookmark, ReportIssueRequest, ResultReport } from '@/types';

export const resultKeys = {
  report: (attemptId: string) => ['result', attemptId] as const,
};

export function useResult(attemptId: string | undefined) {
  return useQuery({
    queryKey: resultKeys.report(attemptId ?? ''),
    queryFn: () => getResult(attemptId ?? ''),
    enabled: Boolean(attemptId),
    // A submitted result does not change, so there is no reason to read it again when the tab gets focus.
    staleTime: 5 * 60_000,
    refetchOnWindowFocus: false,
    // A running attempt (409) or an unknown one (404) will not fix itself on a retry.
    retry: false,
  });
}

interface BookmarkToggle {
  questionId: string;
  /** The saved bookmark's id when the question is saved now, so that the toggle removes it. */
  bookmarkId: string | undefined;
}

/**
 * Saves or un-saves one question and updates the open report at once.
 * It returns the new bookmark id, or undefined after a removal.
 */
export function useToggleBookmark(attemptId: string) {
  const queryClient = useQueryClient();

  return useMutation({
    mutationFn: async ({ questionId, bookmarkId }: BookmarkToggle): Promise<string | undefined> => {
      if (bookmarkId) {
        await removeBookmark(bookmarkId);
        return undefined;
      }
      const saved: Bookmark = await addBookmark({ attemptId, questionId });
      return saved.id;
    },
    onSuccess: (nextBookmarkId, { questionId }) => {
      queryClient.setQueryData<ResultReport>(resultKeys.report(attemptId), (current) =>
        current
          ? {
              ...current,
              questions: current.questions.map((question) =>
                question.id === questionId ? { ...question, bookmarkId: nextBookmarkId } : question,
              ),
            }
          : current,
      );
      void queryClient.invalidateQueries({ queryKey: studentKeys.bookmarks });
    },
  });
}

interface ReportIssueInput extends ReportIssueRequest {
  questionId: string;
}

export function useReportIssue(attemptId: string) {
  return useMutation({
    mutationFn: ({ questionId, ...request }: ReportIssueInput) => reportQuestionIssue(attemptId, questionId, request),
  });
}
