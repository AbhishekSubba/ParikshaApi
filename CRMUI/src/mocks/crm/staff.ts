import { ApiError } from '@/api/errors';
import { isGmail } from '@/lib/gmail';
import type { SubjectChoice, TeacherSubject, Id, InviteStaffRequest, StaffMember, StaffRole, UpdateStaffRequest, User } from '@/types';
import { istAt } from '../dates';
import { deletedIds, platformStore } from '../deleted';
import { taxonomy } from '../admin/taxonomy';
import { mockUsers } from '../users';
import { crm, persistCrm } from './store';

/** Where each person works and when they last opened the app. Names and emails come from the sign-in list. */
const baseDetails: Record<Id, { area: string; lastActiveAt: string | null }> = {
  'stf-001': { area: 'Everything', lastActiveAt: istAt(0, 9, 2) },
  'stf-002': { area: 'Physics · JEE Pune', lastActiveAt: istAt(0, 8, 40) },
  'stf-003': { area: 'Maths · JEE Delhi', lastActiveAt: istAt(-1, 17, 15) },
  'stf-004': { area: 'Leads · JEE, UPSC and Bank', lastActiveAt: istAt(0, 9, 30) },
  'stf-005': { area: 'Leads · NEET and SSC', lastActiveAt: istAt(-2, 12, 5) },
  'stf-006': { area: 'Fees and receipts', lastActiveAt: istAt(0, 9, 11) },
};

function invalid(details: Record<string, string[]>): ApiError {
  return new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Please check the highlighted fields.', details });
}

/** Everyone who works at the institute and still has access, with the admin's changes applied. */
export function listStaff(me: User, withDeleted = false): StaffMember[] {
  const { invited, changes, removed } = crm().staff;
  const fromList: StaffMember[] = mockUsers
    .filter((user) => user.role !== 'student' && !removed.includes(user.id))
    .map((user) => {
      const details = baseDetails[user.id];
      const change = changes[user.id];
      return {
        id: user.id,
        name: user.name,
        email: user.email,
        role: change?.role ?? (user.role as StaffRole),
        area: change?.area ?? details?.area ?? '',
        lastActiveAt: details?.lastActiveAt ?? null,
        isYou: user.id === me.id,
      };
    });
  const fromInvites: StaffMember[] = invited
    .filter((member) => !removed.includes(member.id))
    .map((member) => {
      const change = changes[member.id];
      return { ...member, role: change?.role ?? member.role, area: change?.area ?? member.area, isYou: member.id === me.id };
    });
  // People whose application to teach was approved here.
  const fromApplications: StaffMember[] = platformStore()
    .applications.filter((item) => item.status === 'approved')
    .map((item) => {
      const change = changes[item.userId];
      return { id: item.userId, name: item.name, email: item.email, role: change?.role ?? 'teacher', area: change?.area ?? item.subjects, lastActiveAt: null, isYou: item.userId === me.id };
    });
  const gone = withDeleted ? new Set<Id>() : deletedIds('people');
  return [...fromList, ...fromInvites, ...fromApplications].filter((member) => !gone.has(member.id) && !removed.includes(member.id));
}

/** Only the super admin stands above an admin. */
function checkMayTouchAdmin(me: User, ...roles: StaffRole[]): void {
  if (me.role !== 'superadmin' && roles.includes('admin')) {
    throw new ApiError(403, { code: 'ONLY_SUPER_ADMIN', message: 'Only the super admin can add, change or remove an admin.' });
  }
}

export function inviteStaff(request: InviteStaffRequest, me: User): StaffMember {
  const name = request.name.trim();
  const email = request.email.trim().toLowerCase();
  const details: Record<string, string[]> = {};
  if (name.length < 2) details.name = ['Enter the person\'s name.'];
  if (!isGmail(email)) details.email = ['Staff sign in with Google. Enter a Gmail address.'];
  else if (mockUsers.some((user) => user.email.toLowerCase() === email) || crm().staff.invited.some((member) => member.email.toLowerCase() === email)) {
    details.email = ['This email is already on the list.'];
  }
  if (Object.keys(details).length > 0) throw invalid(details);
  checkMayTouchAdmin(me, request.role);

  const member: Omit<StaffMember, 'isYou'> = {
    id: `stf-inv-${String(crm().staff.invited.length + 1).padStart(3, '0')}`,
    name,
    email,
    role: request.role,
    area: request.area.trim(),
    lastActiveAt: null,
  };
  crm().staff.invited.push(member);
  persistCrm();
  return { ...member, isYou: member.id === me.id };
}

export function updateStaff(id: Id, request: UpdateStaffRequest, me: User): StaffMember {
  const current = listStaff(me).find((member) => member.id === id);
  if (!current) throw new ApiError(404, { code: 'STAFF_NOT_FOUND', message: 'This person is no longer on the staff list.' });
  if (current.isYou && request.role !== current.role) {
    throw new ApiError(409, { code: 'CANNOT_CHANGE_OWN_ROLE', message: 'You cannot change your own role. Ask another admin.' });
  }
  if (!current.isYou) checkMayTouchAdmin(me, current.role, request.role);
  crm().staff.changes[id] = { role: request.role, area: request.area.trim() };
  persistCrm();
  const updated = listStaff(me).find((member) => member.id === id);
  if (!updated) throw new ApiError(404, { code: 'STAFF_NOT_FOUND', message: 'This person is no longer on the staff list.' });
  return updated;
}

export function removeStaff(id: Id, me: User): void {
  const current = listStaff(me).find((member) => member.id === id);
  if (!current) throw new ApiError(404, { code: 'STAFF_NOT_FOUND', message: 'This person is no longer on the staff list.' });
  if (current.isYou) throw new ApiError(409, { code: 'CANNOT_REMOVE_SELF', message: 'You cannot remove your own access.' });
  checkMayTouchAdmin(me, current.role);
  crm().staff.removed.push(id);
  persistCrm();
}

/** People a lead can be given to. */
export function listCounsellors(me: User): { id: Id; name: string }[] {
  return listStaff(me)
    .filter((member) => member.role === 'counsellor')
    .map((member) => ({ id: member.id, name: member.name }));
}

/** A name for an id, even when the person has since lost access, so old leads still say who looked after them. */
export function staffNameOf(id: Id): string {
  const known = mockUsers.find((user) => user.id === id);
  if (known) return known.name;
  return crm().staff.invited.find((member) => member.id === id)?.name ?? 'Former staff';
}

// ------------------------------------------------------------------ A teacher's own subjects

const subjectId = (exam: string, name: string): Id => `${exam}:${name}`;

/** The demo teachers have theirs already. Someone invited here has none until they are chosen. */
const baseSubjects: Record<Id, Id[]> = {
  'stf-002': [subjectId('jee', 'Physics'), subjectId('neet', 'Physics')],
  'stf-003': [subjectId('jee', 'Mathematics')],
};

export function subjectChoices(): SubjectChoice[] {
  return taxonomy().map((exam) => ({ exam: exam.exam, subjects: exam.subjects.map((subject) => ({ id: subjectId(exam.exam, subject.name), name: subject.name })) }));
}

export function teacherSubjects(id: Id): TeacherSubject[] {
  const chosen = new Set(crm().staff.subjects?.[id] ?? baseSubjects[id] ?? []);
  return subjectChoices().flatMap((exam) => exam.subjects.filter((subject) => chosen.has(subject.id)).map((subject) => ({ ...subject, exam: exam.exam })));
}

export function setTeacherSubjects(id: Id, subjectIds: Id[]): TeacherSubject[] {
  crm().staff.subjects = { ...crm().staff.subjects, [id]: subjectIds };
  persistCrm();
  return teacherSubjects(id);
}
