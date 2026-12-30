import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  getDashboard,
  getLeaderboard,
  getProfile,
  listBookmarks,
  listCompletedTests,
  listEnrolledSeries,
  listPayments,
  listSeriesTests,
  removeBookmark,
  updatePreferences,
} from '@/api/student.api';
import type { Bookmark, LeaderboardScope, StudentPreferences, StudentProfile } from '@/types';

export const studentKeys = {
  dashboard: ['student', 'dashboard'] as const,
  series: ['student', 'series'] as const,
  seriesTests: (seriesId: string) => ['student', 'series', seriesId, 'tests'] as const,
  completedTests: ['student', 'tests', 'completed'] as const,
  leaderboard: (testId: string, scope: LeaderboardScope) => ['student', 'leaderboard', testId, scope] as const,
  bookmarks: ['student', 'bookmarks'] as const,
  payments: ['student', 'payments'] as const,
  profile: ['student', 'profile'] as const,
};

export function useDashboard() {
  return useQuery({ queryKey: studentKeys.dashboard, queryFn: getDashboard });
}

export function useEnrolledSeries() {
  return useQuery({ queryKey: studentKeys.series, queryFn: listEnrolledSeries });
}

export function useSeriesTests(seriesId: string | undefined) {
  return useQuery({
    queryKey: studentKeys.seriesTests(seriesId ?? ''),
    queryFn: () => listSeriesTests(seriesId ?? ''),
    enabled: Boolean(seriesId),
  });
}

export function useCompletedTests() {
  return useQuery({ queryKey: studentKeys.completedTests, queryFn: listCompletedTests });
}

export function useLeaderboard(testId: string | undefined, scope: LeaderboardScope) {
  return useQuery({
    queryKey: studentKeys.leaderboard(testId ?? '', scope),
    queryFn: () => getLeaderboard(testId ?? '', scope),
    enabled: Boolean(testId),
  });
}

export function useBookmarks() {
  return useQuery({ queryKey: studentKeys.bookmarks, queryFn: listBookmarks });
}

/** Removes a saved question, then drops it from the cached list so the screen updates at once. */
export function useRemoveBookmark() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (id: string) => removeBookmark(id),
    onSuccess: (_result, id) => {
      queryClient.setQueryData<Bookmark[]>(studentKeys.bookmarks, (current) => current?.filter((bookmark) => bookmark.id !== id));
    },
  });
}

export function usePayments() {
  return useQuery({ queryKey: studentKeys.payments, queryFn: listPayments });
}

/** Off for a visitor who has not signed in: there is no profile. */
export function useProfile(enabled = true) {
  return useQuery({ queryKey: studentKeys.profile, queryFn: getProfile, enabled });
}

/**
 * Saves a preference. The screen changes first and goes back if the save fails,
 * so toggles feel instant.
 */
export function useUpdatePreferences() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (patch: Partial<StudentPreferences>) => updatePreferences(patch),
    onMutate: async (patch) => {
      await queryClient.cancelQueries({ queryKey: studentKeys.profile });
      const previous = queryClient.getQueryData<StudentProfile>(studentKeys.profile);
      if (previous) {
        queryClient.setQueryData<StudentProfile>(studentKeys.profile, { ...previous, preferences: { ...previous.preferences, ...patch } });
      }
      return { previous };
    },
    onError: (_error, _patch, context) => {
      if (context?.previous) queryClient.setQueryData(studentKeys.profile, context.previous);
    },
  });
}
