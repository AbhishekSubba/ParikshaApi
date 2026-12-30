import { ApiError } from '@/api/errors';
import type { AuditEntry, AuditQuery, Id, Paged, PlatformItem, PlatformItemsQuery, PlatformKind, PlatformOverview, Role } from '@/types';
import { allQuestions } from './admin/bank';
import { allStudents, listBatches } from './admin/people';
import { adminSeries } from './admin/seriesStore';
import { allTests } from './admin/tests';
import { listApplications } from './applications';
import { listLeads } from './crm/leads';
import { listStaff } from './crm/staff';
import { istAt } from './dates';
import { deletedAt, markDeleted, markRestored } from './deleted';
import { signedUpUsers, superAdminUser } from './users';

type Row = Omit<PlatformItem, 'deletedAt' | 'canDelete'>;

const longAgo = istAt(-60, 10);

/** Everything of one kind, deleted or not. The stores themselves leave out what was deleted, so they are asked for all of it here. */
function rowsOf(kind: PlatformKind): Row[] {
  switch (kind) {
    case 'people': {
      const person = (id: Id, title: string, detail: string, tag: Role): Row => ({ id, title, detail, tag, createdAt: longAgo });
      return [
        person(superAdminUser.id, superAdminUser.name, superAdminUser.email, 'superadmin'),
        ...listStaff(superAdminUser, true).map((member) => person(member.id, member.name, member.email, member.role)),
        ...signedUpUsers().map((user) => person(user.id, user.name, user.email, 'student')),
        ...allStudents().map((student) => person(student.id, student.name, student.email, 'student')),
      ];
    }
    case 'tests':
      return allTests(true).map((test) => ({ id: test.id, title: test.draft.name, detail: adminSeries(true).find((series) => series.id === test.draft.seriesId)?.name ?? '', tag: test.status, createdAt: `${test.updatedAt}T09:00:00+05:30` }));
    case 'series':
      return adminSeries(true).map((series) => ({ id: series.id, title: series.name, detail: series.exam, tag: series.status, createdAt: longAgo }));
    case 'questions':
      return allQuestions().map((question) => ({ id: question.id, title: `${question.id} ${question.stem.html.replace(/<[^>]*>/g, ' ').trim().slice(0, 140)}`, detail: `${question.subject} / ${question.topic}`, tag: question.status, createdAt: `${question.updatedAt}T09:00:00+05:30` }));
    case 'batches':
      return listBatches().items.map((batch) => ({ id: batch.id, title: batch.name, detail: batch.schedule, tag: batch.exam, createdAt: longAgo }));
    case 'leads':
      return listLeads({}).items.map((lead) => ({ id: lead.id, title: lead.name, detail: lead.exam, tag: lead.stage, createdAt: longAgo }));
    case 'coupons':
      return adminSeries(true).flatMap((series) => series.coupons.map((coupon) => ({ id: `${series.id}:${coupon.code}`, title: coupon.code, detail: series.name, tag: 'active', createdAt: longAgo })));
  }
}

export function listItems(kind: PlatformKind, query: PlatformItemsQuery): Paged<PlatformItem> {
  const needle = (query.search ?? '').trim().toLowerCase();
  const found = rowsOf(kind)
    .map((row) => ({ ...row, deletedAt: deletedAt(kind, row.id), canDelete: row.tag !== 'superadmin' }))
    .filter((row) => (row.deletedAt !== null) === Boolean(query.deleted))
    .filter((row) => needle.length === 0 || `${row.title} ${row.detail}`.toLowerCase().includes(needle));
  const pageSize = query.pageSize ?? 20;
  const page = Math.max(1, query.page ?? 1);
  return { items: found.slice((page - 1) * pageSize, page * pageSize), total: found.length, page, pageSize };
}

function findRow(kind: PlatformKind, id: Id, deleted: boolean): Row {
  const row = rowsOf(kind).find((item) => item.id === id);
  if (!row || (deletedAt(kind, id) !== null) !== deleted) {
    throw new ApiError(404, { code: 'ITEM_NOT_FOUND', message: 'We could not find this. It may have been deleted or brought back already.' });
  }
  return row;
}

export function deleteItem(kind: PlatformKind, id: Id): void {
  if (findRow(kind, id, false).tag === 'superadmin') throw new ApiError(409, { code: 'ITEM_PROTECTED', message: 'A super admin cannot be deleted.' });
  markDeleted(kind, id);
}

export function restoreItem(kind: PlatformKind, id: Id): void {
  findRow(kind, id, true);
  markRestored(kind, id);
}

export function overviewNow(): PlatformOverview {
  const inUse = (kind: PlatformKind): Row[] => rowsOf(kind).filter((row) => deletedAt(kind, row.id) === null);
  const people = inUse('people');
  const count = (role: Role): number => people.filter((row) => row.tag === role).length;
  const tests = allTests();
  const series = adminSeries().filter((item) => item.status === 'published');
  return {
    admins: count('admin'),
    teachers: count('teacher'),
    counsellors: count('counsellor'),
    accounts: count('accounts'),
    students: count('student'),
    studentsThisWeek: signedUpUsers().length,
    guestsThisWeek: 1,
    testSeries: series.filter((item) => item.kind === 'test-series').length,
    previousYearSeries: series.filter((item) => item.kind === 'previous-year').length,
    testsDraft: tests.filter((test) => test.status === 'draft' && (test.review ?? 'draft') !== 'submitted' && test.review !== 'approved').length,
    testsToCheck: tests.filter((test) => test.status === 'draft' && test.review === 'submitted').length,
    testsApproved: tests.filter((test) => test.status === 'draft' && test.review === 'approved').length,
    testsScheduled: tests.filter((test) => test.status === 'scheduled').length,
    testsLive: tests.filter((test) => test.status === 'live').length,
    questions: inUse('questions').length,
    attemptsThisWeek: 1284,
    teacherApplications: listApplications('pending').length,
    openLeads: inUse('leads').filter((row) => row.tag !== 'admitted' && row.tag !== 'lost').length,
  };
}

/** A few lines, so the screen has something to show. The real log is written by the server. */
const auditLines: AuditEntry[] = [
  { action: 'admin-tests.approve', actorName: 'Neha Verma', actorRole: 'Admin', method: 'POST', path: 'api/v1/admin/tests/{id}/approve', hour: 11 },
  { action: 'admin-tests.submit', actorName: 'Rajesh Kulkarni', actorRole: 'Teacher', method: 'POST', path: 'api/v1/admin/tests/{id}/submit', hour: 10 },
  { action: 'crm-fees.record-payment', actorName: 'Sunil Rane', actorRole: 'Accounts', method: 'POST', path: 'api/v1/crm/fees/{studentId}/payments', hour: 9 },
  { action: 'staff.invite', actorName: 'Platform Owner', actorRole: 'SuperAdmin', method: 'POST', path: 'api/v1/crm/staff', hour: 8 },
].map(({ hour, ...line }, index) => ({ ...line, id: `aud-${index + 1}`, at: istAt(-1, hour), statusCode: 200 }));

export function listAudit(query: AuditQuery): Paged<AuditEntry> {
  const found = auditLines.filter((line) => !query.action || line.action.startsWith(query.action.trim()));
  return { items: found, total: found.length, page: 1, pageSize: query.pageSize ?? 20 };
}
