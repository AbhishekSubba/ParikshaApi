import { env } from '@/config/env';
import { adminSeries } from '@/mocks/admin/seriesStore';
import {
  addQuestionsToTest as addToTest,
  approveTest as approveInStore,
  closeTest as closeInStore,
  getTest as findTest,
  listTests as listFromStore,
  mySubjects,
  publishTest as publishInStore,
  requestChanges as requestChangesInStore,
  saveTest as saveToStore,
  submitTest as submitInStore,
} from '@/mocks/admin/tests';
import type { AddQuestionsToTestRequest, AddQuestionsToTestResult, AdminTestRow, MyTestSubjects, Paged, PublishTestRequest, SaveTestRequest, SeriesOption, TestDetail, TestListQuery } from '@/types';
import { requireAdmin, requireStaff } from './adminGuard';
import { ApiError } from './errors';
import { http } from './http';
import { simulate } from './mock';
import { withQuery } from './query';

/**
 * Test series to choose from, with no prices, so teachers can use it too.
 *
 * .NET: GET /api/v1/admin/series/options
 *   200: SeriesOption[]
 */
export async function listSeriesOptions(): Promise<SeriesOption[]> {
  if (!env.useMockApi) return http.get<SeriesOption[]>('/admin/series/options');
  return simulate(() => {
    requireStaff();
    return adminSeries().map(({ id, name, exam, kind }) => ({ id, name, exam, kind }));
  });
}

/**
 * One page of tests: live ones first, then what is coming up, then finished tests.
 *
 * .NET: GET /api/v1/admin/tests?status=&seriesId=&search=&page=&pageSize=
 *   200: Paged<AdminTestRow>
 */
export async function listTests(query: TestListQuery): Promise<Paged<AdminTestRow>> {
  if (!env.useMockApi) return http.get<Paged<AdminTestRow>>(withQuery('/admin/tests', query));
  return simulate(() => {
    requireStaff();
    return listFromStore(query);
  });
}

/**
 * A test with its sections and questions, for the builder.
 *
 * .NET: GET /api/v1/admin/tests/{id}
 *   200: TestDetail
 *   404: { code: "TEST_NOT_FOUND" }
 */
export async function getTest(id: string): Promise<TestDetail> {
  if (!env.useMockApi) return http.get<TestDetail>(`/admin/tests/${encodeURIComponent(id)}`);
  return simulate(() => {
    return findTest(id, requireStaff());
  });
}

/**
 * Saves a new test as a draft.
 *
 * .NET: POST /api/v1/admin/tests
 *   body:    SaveTestRequest
 *   201:     TestDetail
 *   422:     { code: "VALIDATION_FAILED", details: { name: [...] } }
 */
export async function createTest(request: SaveTestRequest): Promise<TestDetail> {
  if (!env.useMockApi) return http.post<TestDetail>('/admin/tests', request);
  return simulate(
    () => {
      const user = requireStaff();
      return saveToStore(null, request.test, user);
    },
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Saves changes to a test that has not opened. A teacher's change to a test that was sent or approved means it is checked again.
 *
 * .NET: PUT /api/v1/admin/tests/{id}
 *   body:    SaveTestRequest
 *   200:     TestDetail
 *   404:     { code: "TEST_NOT_FOUND" }
 *   403:     { code: "TEST_NOT_YOUR_SUBJECT" } | { code: "NO_SUBJECTS_YET" }
 *   409:     { code: "TEST_LOCKED" }  when the test is live or finished
 */
export async function updateTest(id: string, request: SaveTestRequest): Promise<TestDetail> {
  if (!env.useMockApi) return http.put<TestDetail>(`/admin/tests/${encodeURIComponent(id)}`, request);
  return simulate(
    () => {
      const user = requireStaff();
      return saveToStore(id, request.test, user);
    },
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * What the signed-in person may make tests of: everything for an admin, their own subjects for a teacher.
 *
 * .NET: GET /api/v1/admin/tests/my-subjects
 *   200: MyTestSubjects
 */
export async function getMyTestSubjects(): Promise<MyTestSubjects> {
  if (!env.useMockApi) return http.get<MyTestSubjects>('/admin/tests/my-subjects');
  return simulate(() => mySubjects(requireStaff()));
}

/**
 * Sends a complete draft to the admins to check.
 *
 * .NET: POST /api/v1/admin/tests/{id}/submit
 *   200:     TestDetail
 *   409:     { code: "TEST_REVIEW_STATE" }
 *   422:     { code: "TEST_NOT_READY", details: { test: ["Add 3 more Mathematics questions to finish this test."] } }
 */
export async function submitTest(id: string): Promise<TestDetail> {
  if (!env.useMockApi) return http.post<TestDetail>(`/admin/tests/${encodeURIComponent(id)}/submit`);
  return simulate(() => submitInStore(id, requireStaff()), { minMs: 400, maxMs: 800 });
}

/**
 * Verifies a test, so that it may go live. Admins and the super admin only.
 *
 * .NET: POST /api/v1/admin/tests/{id}/approve
 *   body: { submittedAt }   of the version on the screen. 409 TEST_CHANGED when it was sent again since
 *   200:     TestDetail
 *   409:     { code: "TEST_REVIEW_STATE" }  when nobody sent it
 */
export async function approveTest(id: string, submittedAt: string | null): Promise<TestDetail> {
  if (!env.useMockApi) return http.post<TestDetail>(`/admin/tests/${encodeURIComponent(id)}/approve`, { submittedAt });
  return simulate(() => approveInStore(id, submittedAt, requireAdmin()), { minMs: 400, maxMs: 800 });
}

/**
 * Sends a test back with a note of what has to change. Admins and the super admin only.
 *
 * .NET: POST /api/v1/admin/tests/{id}/request-changes
 *   body:    { note: string }
 *   200:     TestDetail
 */
export async function requestTestChanges(id: string, note: string): Promise<TestDetail> {
  if (!env.useMockApi) return http.post<TestDetail>(`/admin/tests/${encodeURIComponent(id)}/request-changes`, { note });
  return simulate(() => requestChangesInStore(id, note, requireAdmin()), { minMs: 400, maxMs: 800 });
}

/**
 * Makes an approved test live, now or at a time to come. It takes times only, never content.
 *
 * .NET: POST /api/v1/admin/tests/{id}/publish
 *   body:    PublishTestRequest
 *   200:     TestDetail
 *   409:     { code: "TEST_NOT_APPROVED" }
 */
export async function publishTest(id: string, request: PublishTestRequest): Promise<TestDetail> {
  if (!env.useMockApi) return http.post<TestDetail>(`/admin/tests/${encodeURIComponent(id)}/publish`, request);
  return simulate(() => publishInStore(id, request, requireStaff()), { minMs: 400, maxMs: 800 });
}

/**
 * Ends a live test. Students who are in the middle keep their time.
 *
 * .NET: POST /api/v1/admin/tests/{id}/close
 *   200:     TestDetail
 *   409:     { code: "TEST_NOT_LIVE" }
 */
export async function closeTest(id: string): Promise<TestDetail> {
  if (!env.useMockApi) return http.post<TestDetail>(`/admin/tests/${encodeURIComponent(id)}/close`);
  return simulate(() => closeInStore(id, requireStaff()), { minMs: 400, maxMs: 800 });
}

/**
 * Puts questions from the bank into the sections of a test, each into the section that takes its subject.
 *
 * .NET: POST /api/v1/admin/tests/{id}/questions
 *   body:    AddQuestionsToTestRequest
 *   200:     AddQuestionsToTestResult
 *   404:     { code: "TEST_NOT_FOUND" }
 *   409:     { code: "TEST_LOCKED" }
 */
export async function addQuestionsToTest(id: string, request: AddQuestionsToTestRequest): Promise<AddQuestionsToTestResult> {
  if (!env.useMockApi) return http.post<AddQuestionsToTestResult>(`/admin/tests/${encodeURIComponent(id)}/questions`, request);
  return simulate(
    () => {
      const user = requireStaff();
      if (request.questionIds.length === 0) {
        throw new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Choose at least one question.' });
      }
      return addToTest(id, request.questionIds, user);
    },
    { minMs: 400, maxMs: 800 },
  );
}
