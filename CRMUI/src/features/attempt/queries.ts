import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { getAttemptSession, getTestBrief, openTestForDemo, startAttempt } from '@/api/attempt.api';
import { studentKeys } from '@/features/student/queries';
import type { QuestionLanguage } from '@/types';

export const attemptKeys = {
  brief: (testId: string) => ['attempt', 'brief', testId] as const,
  session: (attemptId: string) => ['attempt', 'session', attemptId] as const,
};

export function useTestBrief(testId: string | undefined) {
  return useQuery({
    queryKey: attemptKeys.brief(testId ?? ''),
    queryFn: () => getTestBrief(testId ?? ''),
    enabled: Boolean(testId),
    // The window can open while the page is shown, so look again when the student comes back to the tab.
    refetchOnWindowFocus: true,
  });
}

/** After the test lists change (a test started or opened), the lists on other screens must be read again. */
export function useRefreshTestLists() {
  const queryClient = useQueryClient();
  return (testId: string): void => {
    void queryClient.invalidateQueries({ queryKey: attemptKeys.brief(testId) });
    void queryClient.invalidateQueries({ queryKey: studentKeys.dashboard });
    void queryClient.invalidateQueries({ queryKey: studentKeys.series });
    void queryClient.invalidateQueries({ queryKey: studentKeys.completedTests });
  };
}

export function useStartAttempt(testId: string) {
  const refresh = useRefreshTestLists();
  return useMutation({
    mutationFn: (language: QuestionLanguage) => startAttempt(testId, { language }),
    onSuccess: () => refresh(testId),
  });
}

/** Demo only. Opens a test before its date so the whole flow can be tried. */
export function useOpenTestForDemo(testId: string) {
  const refresh = useRefreshTestLists();
  return useMutation({
    mutationFn: () => openTestForDemo(testId),
    onSuccess: () => refresh(testId),
  });
}

/**
 * The paper and the deadline. It is read once and then left alone: the screen keeps its own copy of the answers,
 * and a re-read in the middle of a test would bring back an older copy and throw away what the student just did.
 */
export function useAttemptSession(attemptId: string | undefined) {
  return useQuery({
    queryKey: attemptKeys.session(attemptId ?? ''),
    queryFn: () => getAttemptSession(attemptId ?? ''),
    enabled: Boolean(attemptId),
    staleTime: Infinity,
    gcTime: 0,
    refetchOnWindowFocus: false,
    refetchOnReconnect: false,
    refetchOnMount: 'always',
    retry: false,
  });
}
