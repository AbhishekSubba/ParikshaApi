import { env } from '@/config/env';
import { briefFor, openEarly, saveFor, sessionFor, startAttemptFor, submitFor, syncTestStatuses } from '@/mocks/attempt';
import type {
  AttemptSession,
  SaveAnswersRequest,
  SaveAnswersResponse,
  StartAttemptRequest,
  StartAttemptResponse,
  SubmitAttemptRequest,
  SubmitAttemptResponse,
  TestBrief,
} from '@/types';
import { http } from './http';
import { simulate } from './mock';
import { currentTaker } from './session';

/**
 * Everything the instructions screen shows, and whether the student can start.
 *
 * .NET: GET /api/v1/tests/{testId}/brief
 *   200: TestBrief
 *   404: TEST_NOT_FOUND
 */
export async function getTestBrief(testId: string): Promise<TestBrief> {
  if (!env.useMockApi) return http.get<TestBrief>(`/tests/${testId}/brief`);
  return simulate(() => {
    const taker = currentTaker();
    syncTestStatuses();
    return briefFor(testId, taker === null);
  });
}

/**
 * Starts the clock. The server sets the deadline. If an attempt is already running, it is returned instead.
 *
 * .NET: POST /api/v1/tests/{testId}/attempts
 *   body: StartAttemptRequest
 *   201: StartAttemptResponse
 *   403: NOT_OPEN | TEST_CLOSED | NOT_ENTITLED
 *   403: GUEST_LIMIT_REACHED   a visitor has used the papers that need no sign-in
 *   409: ALREADY_SUBMITTED
 */
export async function startAttempt(testId: string, request: StartAttemptRequest): Promise<StartAttemptResponse> {
  if (!env.useMockApi) return http.post<StartAttemptResponse>(`/tests/${testId}/attempts`, request);
  return simulate(() => {
    return { attemptId: startAttemptFor(testId, request.language, currentTaker() === null) };
  });
}

/**
 * Demo only. Opens a test that is not open yet, so the whole flow can be tried before its date.
 * There is no such endpoint in the real API.
 */
export async function openTestForDemo(testId: string): Promise<void> {
  return simulate(() => {
    openEarly(testId);
  });
}

/**
 * The paper, the saved answers and the deadline. Right answers are never included.
 *
 * .NET: GET /api/v1/attempts/{attemptId}
 *   200: AttemptSession
 *   404: ATTEMPT_NOT_FOUND
 *   409: ATTEMPT_SUBMITTED   open the result instead
 */
export async function getAttemptSession(attemptId: string): Promise<AttemptSession> {
  if (!env.useMockApi) return http.get<AttemptSession>(`/attempts/${attemptId}`);
  return simulate(() => {
    return sessionFor(attemptId);
  });
}

/**
 * Saves the answers that changed. Safe to repeat: the same answer saved twice changes nothing.
 *
 * .NET: PUT /api/v1/attempts/{attemptId}/answers
 *   body: SaveAnswersRequest
 *   200: SaveAnswersResponse
 *   409: ATTEMPT_SUBMITTED | ATTEMPT_ENDED
 */
export async function saveAnswers(attemptId: string, request: SaveAnswersRequest): Promise<SaveAnswersResponse> {
  if (!env.useMockApi) return http.put<SaveAnswersResponse>(`/attempts/${attemptId}/answers`, request);
  return simulate(
    () => {
      // A phone that is offline cannot reach the server. fetch() fails with a TypeError, so the mock does too.
      if (!window.navigator.onLine) throw new TypeError('Failed to fetch');
      return { savedAt: saveFor(attemptId, request) };
    },
    { minMs: 120, maxMs: 350 },
  );
}

/**
 * Ends the attempt for good. Sending the same request twice is fine: the second answer is the first one again.
 *
 * .NET: POST /api/v1/attempts/{attemptId}/submit
 *   body: SubmitAttemptRequest
 *   200: SubmitAttemptResponse
 */
export async function submitAttempt(attemptId: string, request: SubmitAttemptRequest): Promise<SubmitAttemptResponse> {
  if (!env.useMockApi) return http.post<SubmitAttemptResponse>(`/attempts/${attemptId}/submit`, request);
  return simulate(
    () => {
      if (!window.navigator.onLine) throw new TypeError('Failed to fetch');
      return submitFor(attemptId, request);
    },
    { minMs: 400, maxMs: 800 },
  );
}
