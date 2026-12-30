import { ApiError } from '@/api/errors';
import { degreeProblem } from '@/lib/degreeFile';
import type { ApplicationStatus, ApplyAsTeacherRequest, Id, MyTeacherApplication, TeacherApplication, User } from '@/types';
import { setTeacherSubjects } from './crm/staff';
import { istAt } from './dates';
import { platformStore, savePlatformStore, type StoredApplication } from './deleted';

/** One application waits when the demo opens, so the staff page has something to decide on. */
const example: StoredApplication = {
  id: 'app-001',
  userId: 'stu-app-1',
  name: 'Farah Siddiqui',
  email: 'farah.siddiqui.chem@gmail.com',
  qualification: 'M.Sc. Chemistry',
  subjects: 'Chemistry for JEE and NEET',
  experience: 'Six years at a school in Lucknow.',
  phone: '9820011234',
  status: 'pending',
  note: null,
  decidedBy: '',
  appliedAt: istAt(-1, 16),
  decidedAt: null,
  fileName: 'degree.pdf',
  fileType: 'application/pdf',
  fileSize: 412_000,
};

function all(): StoredApplication[] {
  const saved = platformStore().applications;
  return saved.some((item) => item.id === example.id) ? saved : [...saved, example];
}

function save(changed: StoredApplication): void {
  const store = platformStore();
  savePlatformStore({ ...store, applications: [changed, ...all().filter((item) => item.id !== changed.id)] });
}

export function myApplication(user: User): MyTeacherApplication {
  const mine = all()
    .filter((item) => item.userId === user.id)
    .sort((a, b) => b.appliedAt.localeCompare(a.appliedAt))[0];
  if (!mine) return { status: 'none', qualification: '', subjects: '', appliedAt: null, decidedAt: null };
  return {
    status: mine.status,
    qualification: mine.qualification,
    subjects: mine.subjects,
    ...(mine.status === 'rejected' && mine.note ? { note: mine.note } : {}),
    appliedAt: mine.appliedAt,
    decidedAt: mine.decidedAt,
  };
}

export function apply(user: User, request: ApplyAsTeacherRequest): MyTeacherApplication {
  if (myApplication(user).status === 'pending') throw new ApiError(409, { code: 'APPLICATION_PENDING', message: 'Your application is with us already. An admin will answer it.' });
  if (degreeProblem(request.document)) {
    throw new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Some details need your attention.', details: { document: ['Upload a PDF, JPG or PNG file.'] } });
  }
  // The demo keeps the name and the size of the file, not the file: a browser's storage is too small for it.
  save({
    id: `app-${Date.now().toString(36)}`,
    userId: user.id,
    name: user.name,
    email: user.email,
    qualification: request.qualification.trim(),
    subjects: request.subjects.trim(),
    experience: request.experience.trim(),
    phone: request.phone.trim() || null,
    status: 'pending',
    note: null,
    decidedBy: '',
    appliedAt: new Date().toISOString(),
    decidedAt: null,
    fileName: request.document.name,
    fileType: request.document.type,
    fileSize: request.document.size,
  });
  return myApplication(user);
}

export function listApplications(status: ApplicationStatus | undefined): TeacherApplication[] {
  return all()
    .filter((item) => !status || item.status === status)
    .sort((a, b) => Number(b.status === 'pending') - Number(a.status === 'pending') || a.appliedAt.localeCompare(b.appliedAt))
    .map(({ userId: _userId, ...item }) => item);
}

function waiting(id: Id): StoredApplication {
  const found = all().find((item) => item.id === id);
  if (!found) throw new ApiError(404, { code: 'APPLICATION_NOT_FOUND', message: 'We could not find this application.' });
  if (found.status !== 'pending') throw new ApiError(409, { code: 'APPLICATION_DECIDED', message: 'Someone has already decided on this application. Load the page again.' });
  return found;
}

export function documentOf(id: Id): Blob {
  const found = all().find((item) => item.id === id);
  if (!found) throw new ApiError(404, { code: 'APPLICATION_NOT_FOUND', message: 'We could not find this application.' });
  return new Blob([`Demo build: the file "${found.fileName}" of ${found.name} is not kept in the browser.`], { type: 'text/plain' });
}

export function approve(id: Id, subjectIds: Id[], me: User): void {
  const found = waiting(id);
  save({ ...found, status: 'approved', decidedBy: me.name, decidedAt: new Date().toISOString() });
  setTeacherSubjects(found.userId, subjectIds);
}

export function reject(id: Id, note: string, me: User): void {
  const found = waiting(id);
  if (note.trim().length === 0) {
    throw new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Some details need your attention.', details: { note: ['Write a short reason. The person will read it.'] } });
  }
  save({ ...found, status: 'rejected', note: note.trim(), decidedBy: me.name, decidedAt: new Date().toISOString() });
}
