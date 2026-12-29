import { env } from '@/config/env';
import { cancelImport as cancel, confirmImport as confirm, errorReportCsv, previewImport, sampleQuestionsCsv, templateCsv } from '@/mocks/admin/importer';
import type { ImportKind, ImportPreview, ImportResult } from '@/types';
import { requireAdmin, requireStaff } from './adminGuard';
import { http } from './http';
import { simulate } from './mock';

/**
 * Checks an uploaded sheet and reports what would be imported. Nothing is saved yet.
 *
 * .NET: POST /api/v1/admin/imports
 *   body:    multipart/form-data { kind: "questions" | "students", file: .xlsx or .csv, at most 10 MB }
 *   200:     ImportPreview
 *   413:     { code: "FILE_TOO_LARGE" }
 *   415:     { code: "FILE_TYPE_NOT_SUPPORTED" }
 *   422:     { code: "IMPORT_COLUMNS_MISSING" | "IMPORT_EMPTY" }
 */
export async function uploadImport(kind: ImportKind, file: File): Promise<ImportPreview> {
  if (!env.useMockApi) {
    const form = new FormData();
    form.set('kind', kind);
    form.set('file', file);
    return http.postForm<ImportPreview>('/admin/imports', form);
  }
  // The mock reads the file in the browser, so the wait covers a real upload and check.
  await simulate(() => (kind === 'students' ? requireAdmin() : requireStaff()), { minMs: 500, maxMs: 900 });
  return previewImport(kind, file);
}

/**
 * Saves the valid rows of a checked sheet. Questions come in as drafts. Students come in as invited.
 *
 * .NET: POST /api/v1/admin/imports/{importId}/confirm
 *   200: ImportResult
 *   404: { code: "IMPORT_EXPIRED" }
 */
export async function confirmImport(importId: string): Promise<ImportResult> {
  if (!env.useMockApi) return http.post<ImportResult>(`/admin/imports/${encodeURIComponent(importId)}/confirm`);
  return simulate(
    () => {
      const user = requireStaff();
      return confirm(importId, user.name);
    },
    { minMs: 600, maxMs: 1100 },
  );
}

/**
 * Throws a checked sheet away.
 *
 * .NET: DELETE /api/v1/admin/imports/{importId}
 *   204
 */
export async function cancelImport(importId: string): Promise<void> {
  if (!env.useMockApi) return http.delete<void>(`/admin/imports/${encodeURIComponent(importId)}`);
  return simulate(() => {
    requireStaff();
    cancel(importId);
  });
}

/**
 * The rows that failed, as a CSV file.
 *
 * .NET: GET /api/v1/admin/imports/{importId}/errors
 *   200: text/csv   Row, Column, Problem, How to fix
 */
export async function getErrorReport(importId: string): Promise<string> {
  if (!env.useMockApi) return http.getText(`/admin/imports/${encodeURIComponent(importId)}/errors`);
  return simulate(() => {
    requireStaff();
    return errorReportCsv(importId);
  });
}

/**
 * An empty sheet with the right columns and one or two example rows.
 *
 * .NET: GET /api/v1/admin/imports/template?kind=questions|students
 *   200: text/csv
 */
export async function getImportTemplate(kind: ImportKind): Promise<string> {
  if (!env.useMockApi) return http.getText(`/admin/imports/template?kind=${kind}`);
  return simulate(() => templateCsv(kind));
}

/** Demo only: a sheet of 120 questions with 8 mistakes, so the error report can be seen. The real API has no such endpoint. */
export async function getSampleSheet(): Promise<string> {
  return simulate(() => sampleQuestionsCsv());
}
