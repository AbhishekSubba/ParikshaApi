import { env } from '@/config/env';
import { adminSeries } from '@/mocks/admin/seriesStore';
import { addQuestionsToTest as addToTest, getTest as findTest, listTests as listFromStore, saveTest as saveToStore, scheduleTest as scheduleInStore } from '@/mocks/admin/tests';
import type { AddQuestionsToTestRequest, AddQuestionsToTestResult, AdminTestRow, Paged, SaveTestRequest, ScheduleTestRequest, SeriesOption, TestDetail, TestListQuery } from '@/types';
import { requireStaff } from './adminGuard';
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
    return adminSeries().map(({ id, name, exam }) => ({ id, name, exam }));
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
    requireStaff();
    return findTest(id);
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
      return saveToStore(null, request.test, user.name);
    },
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Saves changes to a test that has not opened. A scheduled test that is no longer complete goes back to draft.
 *
 * .NET: PUT /api/v1/admin/tests/{id}
 *   body:    SaveTestRequest
 *   200:     TestDetail
 *   404:     { code: "TEST_NOT_FOUND" }
 *   409:     { code: "TEST_LOCKED" }  when the test is live or finished
 */
export async function updateTest(id: string, request: SaveTestRequest): Promise<TestDetail> {
  if (!env.useMockApi) return http.put<TestDetail>(`/admin/tests/${encodeURIComponent(id)}`, request);
  return simulate(
    () => {
      const user = requireStaff();
      findTest(id);
      return saveToStore(id, request.test, user.name);
    },
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Saves the test and opens it for students. Refused until every section has its questions and the date is set.
 *
 * .NET: POST /api/v1/admin/tests/{id}/schedule        (a test that is already saved)
 *       POST /api/v1/admin/tests/schedule             (a new test, saved and scheduled in one step)
 *   body:    ScheduleTestRequest
 *   200:     TestDetail
 *   409:     { code: "TEST_LOCKED" }
 *   422:     { code: "TEST_NOT_READY", details: { test: ["Add 3 more Mathematics questions to schedule this test."] } }
 */
export async function scheduleTest(id: string | null, request: ScheduleTestRequest): Promise<TestDetail> {
  if (!env.useMockApi) {
    return http.post<TestDetail>(id ? `/admin/tests/${encodeURIComponent(id)}/schedule` : '/admin/tests/schedule', request);
  }
  return simulate(
    () => {
      const user = requireStaff();
      if (id) findTest(id);
      return scheduleInStore(id, request.test, user.name);
    },
    { minMs: 500, maxMs: 900 },
  );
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
      return addToTest(id, request.questionIds, user.name);
    },
    { minMs: 400, maxMs: 800 },
  );
}
