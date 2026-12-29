import { env } from '@/config/env';
import { inviteStaff as saveInvite, listStaff as listFromStore, removeStaff as saveRemove, updateStaff as saveUpdate } from '@/mocks/crm/staff';
import type { Id, InviteStaffRequest, StaffMember, UpdateStaffRequest } from '@/types';
import { requirePermission } from './crmGuard';
import { http } from './http';
import { simulate } from './mock';

/**
 * Everyone who works at the institute and can sign in.
 *
 * .NET: GET /api/v1/crm/staff
 *   200: StaffMember[]
 */
export async function listStaff(): Promise<StaffMember[]> {
  if (!env.useMockApi) return http.get<StaffMember[]>('/crm/staff');
  return simulate(() => listFromStore(requirePermission('manage-staff')));
}

/**
 * Lets a person sign in with their Google account, with a role.
 *
 * .NET: POST /api/v1/crm/staff
 *   body:    InviteStaffRequest
 *   201:     StaffMember
 *   422:     { code: "VALIDATION_FAILED", details: { email: ["This email is already on the list."] } }
 */
export async function inviteStaff(request: InviteStaffRequest): Promise<StaffMember> {
  if (!env.useMockApi) return http.post<StaffMember>('/crm/staff', request);
  return simulate(
    () => saveInvite(request, requirePermission('manage-staff')),
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Changes a person's role and area. Takes effect the next time they sign in.
 *
 * .NET: PUT /api/v1/crm/staff/{id}
 *   body:    UpdateStaffRequest
 *   200:     StaffMember
 *   409:     { code: "CANNOT_CHANGE_OWN_ROLE" } | { code: "LAST_ADMIN" }
 */
export async function updateStaff(id: Id, request: UpdateStaffRequest): Promise<StaffMember> {
  if (!env.useMockApi) return http.put<StaffMember>(`/crm/staff/${encodeURIComponent(id)}`, request);
  return simulate(
    () => saveUpdate(id, request, requirePermission('manage-staff')),
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Takes away a person's access.
 *
 * .NET: DELETE /api/v1/crm/staff/{id}
 *   204: no content
 *   409: { code: "CANNOT_REMOVE_SELF" } | { code: "LAST_ADMIN" }
 */
export async function removeStaff(id: Id): Promise<void> {
  if (!env.useMockApi) return http.delete<void>(`/crm/staff/${encodeURIComponent(id)}`);
  return simulate(
    () => saveRemove(id, requirePermission('manage-staff')),
    { minMs: 400, maxMs: 800 },
  );
}
