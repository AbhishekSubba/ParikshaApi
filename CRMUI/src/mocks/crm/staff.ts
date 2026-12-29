import { ApiError } from '@/api/errors';
import { isGmail } from '@/lib/gmail';
import type { Id, InviteStaffRequest, StaffMember, StaffRole, UpdateStaffRequest, User } from '@/types';
import { istAt } from '../dates';
import { mockUsers } from '../users';
import { crm, persistCrm } from './store';

/** Where each person works and when they last opened the app. Names and emails come from the sign-in list. */
const baseDetails: Record<Id, { area: string; lastActiveAt: string | null }> = {
  'stf-001': { area: 'Whole institute', lastActiveAt: istAt(0, 9, 2) },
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
export function listStaff(me: User): StaffMember[] {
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
  return [...fromList, ...fromInvites];
}

function adminCount(me: User): number {
  return listStaff(me).filter((member) => member.role === 'admin').length;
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
  if (current.role === 'admin' && request.role !== 'admin' && adminCount(me) <= 1) {
    throw new ApiError(409, { code: 'LAST_ADMIN', message: 'The institute needs at least one admin.' });
  }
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
  if (current.role === 'admin' && adminCount(me) <= 1) throw new ApiError(409, { code: 'LAST_ADMIN', message: 'The institute needs at least one admin.' });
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
