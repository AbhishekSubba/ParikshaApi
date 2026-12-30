import { adminRoles, testMakerRoles } from '@/lib/permissions';
import type { Role, User } from '@/types';
import { ApiError } from './errors';
import { currentUser } from './session';

function needRole(roles: readonly Role[]): User {
  const user = currentUser();
  if (!roles.includes(user.role)) {
    throw new ApiError(403, { code: 'FORBIDDEN', message: 'Your account does not have access to this. Ask an admin if you need it.' });
  }
  return user;
}

/** The mock API refuses what the real one will refuse. Teachers and admins can use the question bank and tests. */
export function requireStaff(): User {
  return needRole(testMakerRoles);
}

/** Series, pricing, students and batches belong to the admins. */
export function requireAdmin(): User {
  return needRole(adminRoles);
}

/** Only the platform owner. */
export function requireSuperAdmin(): User {
  return needRole(['superadmin']);
}
