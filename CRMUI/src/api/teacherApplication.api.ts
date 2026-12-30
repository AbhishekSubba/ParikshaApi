import { env } from '@/config/env';
import { apply, approve, documentOf, listApplications, myApplication, reject } from '@/mocks/applications';
import type { ApplicationStatus, ApplyAsTeacherRequest, Id, MyTeacherApplication, TeacherApplication } from '@/types';
import { requireAdmin } from './adminGuard';
import { http } from './http';
import { simulate } from './mock';
import { withQuery } from './query';
import { currentUser } from './session';

/**
 * The signed-in person's own application to teach.
 *
 * .NET: GET /api/v1/me/teacher-application      (student, applicant)
 *   200: MyTeacherApplication   status "none" when they never applied
 */
export async function getMyApplication(): Promise<MyTeacherApplication> {
  if (!env.useMockApi) return http.get<MyTeacherApplication>('/me/teacher-application');
  return simulate(() => myApplication(currentUser()));
}

/**
 * Applies to teach, with the degree as a file. The account waits as an applicant until an admin answers.
 *
 * .NET: POST /api/v1/me/teacher-application      (student)   multipart/form-data
 *   200: MyTeacherApplication
 *   409: { code: "APPLICATION_PENDING" }
 *   422: { code: "VALIDATION_FAILED", details: { document: ["Upload a PDF, JPG or PNG file."] } }
 */
export async function applyAsTeacher(request: ApplyAsTeacherRequest): Promise<MyTeacherApplication> {
  if (!env.useMockApi) {
    const form = new FormData();
    form.set('qualification', request.qualification);
    form.set('subjects', request.subjects);
    form.set('experience', request.experience);
    form.set('phone', request.phone);
    form.set('document', request.document);
    return http.postForm<MyTeacherApplication>('/me/teacher-application', form);
  }
  return simulate(() => apply(currentUser(), request), { minMs: 500, maxMs: 900 });
}

/**
 * Applications for the staff page, the waiting ones first.
 *
 * .NET: GET /api/v1/crm/teacher-applications?status=      (admin, super admin)
 *   200: TeacherApplication[]
 */
export async function listTeacherApplications(status?: ApplicationStatus): Promise<TeacherApplication[]> {
  if (!env.useMockApi) return http.get<TeacherApplication[]>(withQuery('/crm/teacher-applications', { status }));
  return simulate(() => {
    requireAdmin();
    return listApplications(status);
  });
}

/**
 * The degree somebody handed in. The server writes down who opened it.
 *
 * .NET: GET /api/v1/crm/teacher-applications/{id}/document      (admin, super admin)
 *   200: the file
 */
export async function getApplicationDocument(id: Id): Promise<Blob> {
  if (!env.useMockApi) return http.getBlob(`/crm/teacher-applications/${encodeURIComponent(id)}/document`);
  return simulate(() => {
    requireAdmin();
    return documentOf(id);
  });
}

/**
 * Makes the applicant a teacher, with the subjects chosen.
 *
 * .NET: POST /api/v1/crm/teacher-applications/{id}/approve      (admin, super admin)
 *   body: { subjectIds: Id[] }
 *   204
 *   409: { code: "APPLICATION_DECIDED" }
 */
export async function approveApplication(id: Id, subjectIds: Id[]): Promise<void> {
  if (!env.useMockApi) return http.post<void>(`/crm/teacher-applications/${encodeURIComponent(id)}/approve`, { subjectIds });
  return simulate(() => approve(id, subjectIds, requireAdmin()));
}

/**
 * Turns an application down with a reason the person reads.
 *
 * .NET: POST /api/v1/crm/teacher-applications/{id}/reject      (admin, super admin)
 *   body: { note: string }
 *   204
 */
export async function rejectApplication(id: Id, note: string): Promise<void> {
  if (!env.useMockApi) return http.post<void>(`/crm/teacher-applications/${encodeURIComponent(id)}/reject`, { note });
  return simulate(() => reject(id, note, requireAdmin()));
}
