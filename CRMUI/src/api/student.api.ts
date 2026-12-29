import { env } from '@/config/env';
import { STORAGE_KEYS } from '@/config/constants';
import { readJson, writeJson } from '@/lib/storage';
import {
  buildDashboard,
  buildLeaderboard,
  defaultPreferences,
  buildEnrolled,
  initialPayments,
  studentTests,
} from '@/mocks/student';
import type {
  AddBookmarkRequest,
  Bookmark,
  EnrolledSeries,
  LeaderboardScope,
  LeaderboardView,
  Payment,
  StudentDashboard,
  StudentPreferences,
  StudentProfile,
  StudentTest,
} from '@/types';
import { ApiError } from './errors';
import { http } from './http';
import { progressOf, syncTestStatuses } from '@/mocks/attempt';
import { bookmarkQuestion } from '@/mocks/result';
import { bookmarksNow, removeBookmarkFromStore } from '@/mocks/bookmarks';
import { simulate } from './mock';
import { currentUser } from './session';

/**
 * The home screen in one call.
 *
 * .NET: GET /api/v1/me/dashboard
 *   200: StudentDashboard
 */
export async function getDashboard(): Promise<StudentDashboard> {
  if (!env.useMockApi) return http.get<StudentDashboard>('/me/dashboard');
  return simulate(() => {
    currentUser();
    syncTestStatuses();
    const dashboard = buildDashboard();
    const progress = dashboard.resume ? progressOf(dashboard.resume.attemptId) : undefined;
    return dashboard.resume && progress ? { ...dashboard, resume: { ...dashboard.resume, ...progress } } : dashboard;
  });
}

/**
 * Series the student has bought.
 *
 * .NET: GET /api/v1/me/series
 *   200: EnrolledSeries[]
 */
export async function listEnrolledSeries(): Promise<EnrolledSeries[]> {
  if (!env.useMockApi) return http.get<EnrolledSeries[]>('/me/series');
  return simulate(() => {
    currentUser();
    syncTestStatuses();
    return buildEnrolled();
  });
}

/**
 * Every test in one bought series, with the student's own status and score on each.
 *
 * .NET: GET /api/v1/me/series/{seriesId}/tests
 *   200: StudentTest[]
 *   404: { code: "SERIES_NOT_FOUND" }  when the student has not bought it
 */
export async function listSeriesTests(seriesId: string): Promise<StudentTest[]> {
  if (!env.useMockApi) return http.get<StudentTest[]>(`/me/series/${encodeURIComponent(seriesId)}/tests`);
  return simulate(() => {
    currentUser();
    syncTestStatuses();
    if (!buildEnrolled().some((series) => series.id === seriesId)) {
      throw new ApiError(404, { code: 'SERIES_NOT_FOUND', message: 'You have not joined this test series.' });
    }
    return studentTests.filter((test) => test.seriesId === seriesId);
  });
}

/**
 * Tests the student has submitted, newest first. The leaderboard test picker uses it.
 *
 * .NET: GET /api/v1/me/tests?status=completed
 *   200: StudentTest[]
 */
export async function listCompletedTests(): Promise<StudentTest[]> {
  if (!env.useMockApi) return http.get<StudentTest[]>('/me/tests?status=completed');
  return simulate(() => {
    currentUser();
    syncTestStatuses();
    return studentTests.filter((test) => test.status === 'completed').sort((a, b) => b.opensAt.localeCompare(a.opensAt));
  });
}

/**
 * Ranking for one test.
 *
 * .NET: GET /api/v1/tests/{testId}/leaderboard?scope=all-india|my-batch|my-city
 *   200: LeaderboardView
 *   404: { code: "TEST_NOT_FOUND" }
 */
export async function getLeaderboard(testId: string, scope: LeaderboardScope): Promise<LeaderboardView> {
  if (!env.useMockApi) return http.get<LeaderboardView>(`/tests/${encodeURIComponent(testId)}/leaderboard?scope=${scope}`);
  return simulate(() => {
    const user = currentUser();
    syncTestStatuses();
    const test = studentTests.find((candidate) => candidate.id === testId && candidate.status === 'completed');
    if (!test) {
      throw new ApiError(404, { code: 'TEST_NOT_FOUND', message: 'We could not find a result for this test.' });
    }
    return buildLeaderboard(test, scope, user.name);
  });
}

/**
 * Questions the student saved while reviewing results.
 *
 * .NET: GET /api/v1/me/bookmarks
 *   200: Bookmark[]
 */
export async function listBookmarks(): Promise<Bookmark[]> {
  if (!env.useMockApi) return http.get<Bookmark[]>('/me/bookmarks');
  return simulate(() => {
    currentUser();
    return bookmarksNow();
  });
}

/**
 * Saves a question from a result so the student can come back to it.
 * Saving the same question twice returns the one that is already saved.
 *
 * .NET: POST /api/v1/me/bookmarks
 *   body: AddBookmarkRequest
 *   201: Bookmark
 *   404: QUESTION_NOT_IN_ATTEMPT
 */
export async function addBookmark(request: AddBookmarkRequest): Promise<Bookmark> {
  if (!env.useMockApi) return http.post<Bookmark>('/me/bookmarks', request);
  return simulate(() => {
    currentUser();
    return bookmarkQuestion(request.attemptId, request.questionId);
  });
}

/**
 * .NET: DELETE /api/v1/me/bookmarks/{id}
 *   204: no body
 */
export async function removeBookmark(id: string): Promise<void> {
  if (!env.useMockApi) return http.delete<void>(`/me/bookmarks/${encodeURIComponent(id)}`);
  return simulate(() => {
    currentUser();
    removeBookmarkFromStore(id);
  });
}

/**
 * Payment history, newest first.
 *
 * .NET: GET /api/v1/me/payments
 *   200: Payment[]
 */
export async function listPayments(): Promise<Payment[]> {
  if (!env.useMockApi) return http.get<Payment[]>('/me/payments');
  return simulate(() => {
    currentUser();
    return initialPayments;
  });
}

function readPreferences(): StudentPreferences {
  return { ...defaultPreferences, ...readJson<Partial<StudentPreferences>>(STORAGE_KEYS.mockPrefs, {}) };
}

/**
 * .NET: GET /api/v1/me/profile
 *   200: StudentProfile
 */
export async function getProfile(): Promise<StudentProfile> {
  if (!env.useMockApi) return http.get<StudentProfile>('/me/profile');
  return simulate(() => {
    const user = currentUser();
    return {
      id: user.id,
      name: user.name,
      email: user.email,
      phone: user.phone ?? '',
      city: user.city ?? '',
      batchName: user.batchName ?? null,
      preferences: readPreferences(),
    };
  });
}

/**
 * Changes one or more preferences and returns all of them.
 *
 * .NET: PATCH /api/v1/me/preferences
 *   body: Partial<StudentPreferences>
 *   200:  StudentPreferences
 */
export async function updatePreferences(patch: Partial<StudentPreferences>): Promise<StudentPreferences> {
  if (!env.useMockApi) return http.patch<StudentPreferences>('/me/preferences', patch);
  return simulate(() => {
    currentUser();
    const next = { ...readPreferences(), ...patch };
    writeJson(STORAGE_KEYS.mockPrefs, next);
    return next;
  });
}
