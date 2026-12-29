import { env } from '@/config/env';
import { addStudent as saveStudent, addStudentsToBatch as saveToBatch, createBatch as saveBatch, exportStudentsCsv, getBatch as findBatch, listBatches as listFromStore, listStudents as listFromStudents } from '@/mocks/admin/people';
import type {
  AddStudentRequest,
  AddStudentsToBatchRequest,
  AddStudentsToBatchResult,
  Batch,
  BatchDetail,
  BatchList,
  CreateBatchRequest,
  Student,
  StudentPage,
  StudentQuery,
} from '@/types';
import { requireAdmin, requireStaff } from './adminGuard';
import { http } from './http';
import { simulate } from './mock';
import { withQuery } from './query';

/**
 * One page of students, with the totals for the whole institute.
 *
 * .NET: GET /api/v1/admin/students?batchId=&seriesId=&city=&status=&search=&sort=&order=&page=&pageSize=
 *   200: StudentPage
 */
export async function listStudents(query: StudentQuery): Promise<StudentPage> {
  if (!env.useMockApi) return http.get<StudentPage>(withQuery('/admin/students', query));
  return simulate(() => {
    requireAdmin();
    return listFromStudents(query);
  });
}

/**
 * Every student that matches the filters, as a CSV file. Not only the page on screen.
 *
 * .NET: GET /api/v1/admin/students/export?batchId=&seriesId=&city=&status=&search=
 *   200: text/csv
 */
export async function exportStudents(query: StudentQuery): Promise<string> {
  if (!env.useMockApi) return http.getText(withQuery('/admin/students/export', { ...query, page: undefined, pageSize: undefined }));
  return simulate(
    () => {
      requireAdmin();
      return exportStudentsCsv(query);
    },
    { minMs: 500, maxMs: 900 },
  );
}

/**
 * Adds a student. They can sign in with Google as soon as this succeeds.
 *
 * .NET: POST /api/v1/admin/students
 *   body:    AddStudentRequest
 *   201:     Student
 *   409:     { code: "BATCH_FULL" }
 *   422:     { code: "VALIDATION_FAILED", details: { email: ["A student with this email is already on the list."] } }
 */
export async function addStudent(request: AddStudentRequest): Promise<Student> {
  if (!env.useMockApi) return http.post<Student>('/admin/students', request);
  return simulate(
    () => {
      requireAdmin();
      return saveStudent(request);
    },
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Every running batch.
 *
 * .NET: GET /api/v1/admin/batches
 *   200: BatchList
 */
export async function listBatches(): Promise<BatchList> {
  if (!env.useMockApi) return http.get<BatchList>('/admin/batches');
  return simulate(() => {
    requireStaff();
    return listFromStore();
  });
}

/**
 * One batch with its series and its newest students.
 *
 * .NET: GET /api/v1/admin/batches/{id}
 *   200: BatchDetail
 *   404: { code: "BATCH_NOT_FOUND" }
 */
export async function getBatch(id: string): Promise<BatchDetail> {
  if (!env.useMockApi) return http.get<BatchDetail>(`/admin/batches/${encodeURIComponent(id)}`);
  return simulate(() => {
    requireStaff();
    return findBatch(id);
  });
}

/**
 * Opens a new batch.
 *
 * .NET: POST /api/v1/admin/batches
 *   body:    CreateBatchRequest
 *   201:     Batch
 *   422:     { code: "VALIDATION_FAILED", details: { name: [...] } }
 */
export async function createBatch(request: CreateBatchRequest): Promise<Batch> {
  if (!env.useMockApi) return http.post<Batch>('/admin/batches', request);
  return simulate(
    () => {
      requireAdmin();
      return saveBatch(request);
    },
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Puts students who are already on the list into a batch, by their Gmail address.
 *
 * .NET: POST /api/v1/admin/batches/{id}/students
 *   body:    AddStudentsToBatchRequest
 *   200:     AddStudentsToBatchResult
 *   404:     { code: "BATCH_NOT_FOUND" }
 *   409:     { code: "BATCH_FULL" }
 */
export async function addStudentsToBatch(id: string, request: AddStudentsToBatchRequest): Promise<AddStudentsToBatchResult> {
  if (!env.useMockApi) return http.post<AddStudentsToBatchResult>(`/admin/batches/${encodeURIComponent(id)}/students`, request);
  return simulate(
    () => {
      requireAdmin();
      return saveToBatch(id, request);
    },
    { minMs: 400, maxMs: 800 },
  );
}
