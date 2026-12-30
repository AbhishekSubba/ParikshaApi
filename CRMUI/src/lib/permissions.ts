import type { Permission, Role } from '@/types';

/** The rows of the "What each role can do" table, in the order they are shown. */
export const permissionList: readonly Permission[] = [
  'view-students',
  'edit-questions',
  'publish-tests',
  'view-leads',
  'edit-leads',
  'collect-fees',
  'see-revenue',
  'send-whatsapp',
  'manage-staff',
];

const all: readonly Permission[] = permissionList;

/**
 * What each role may do. The menu, the routes and the mock API all read this one table,
 * so the screen on "Staff and roles" can never disagree with what the app does.
 * The real API keeps the same table on the server.
 */
const byRole: Record<Role, readonly Permission[]> = {
  superadmin: all,
  student: [],
  applicant: [],
  teacher: ['view-students', 'edit-questions', 'publish-tests'],
  counsellor: ['view-students', 'view-leads', 'edit-leads', 'send-whatsapp'],
  accounts: ['view-students', 'collect-fees', 'see-revenue'],
  admin: all,
};

/** The admin or the super admin. */
export function isAdmin(role: Role | undefined): boolean {
  return role === 'admin' || role === 'superadmin';
}

/** Roles for routes, menus and the mock API. */
export const adminRoles: readonly Role[] = ['superadmin', 'admin'];
export const testMakerRoles: readonly Role[] = ['superadmin', 'admin', 'teacher'];
export const staffRoles: readonly Role[] = ['superadmin', 'admin', 'teacher', 'counsellor', 'accounts'];

export function can(role: Role, permission: Permission): boolean {
  return byRole[role].includes(permission);
}

/** Every role that holds at least one of the permissions. */
export function rolesWith(...permissions: Permission[]): Role[] {
  return (Object.keys(byRole) as Role[]).filter((role) => permissions.some((permission) => can(role, permission)));
}
