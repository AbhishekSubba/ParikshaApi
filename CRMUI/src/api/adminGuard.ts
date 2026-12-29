import type { Role, User } from '@/types';
import { ApiError } from './errors';
import { currentUser } from './session';

function needRole(roles: Role[]): User {
  const user = currentUser();
  if (!roles.includes(user.role)) {
    throw new ApiError(403, { code: 'FORBIDDEN', message: 'Your account does not have access to this. Ask the institute admin if you need it.' });
  }
  return user;
}

/** The mock API refuses what the real one will refuse. Teachers and admins can use the question bank and tests. */
export function requireStaff(): User {
  return needRole(['admin', 'teacher']);
}

/** Series, pricing, students and batches belong to the institute admin. */
export function requireAdmin(): User {
  return needRole(['admin']);
}
