import type { Permission, User } from '@/types';
import { can } from '@/lib/permissions';
import { ApiError } from './errors';
import { currentUser } from './session';

/** The mock API refuses what the real one will refuse: it checks the signed-in person's role against the permission table. */
export function requirePermission(...permissions: Permission[]): User {
  const user = currentUser();
  if (!permissions.some((permission) => can(user.role, permission))) {
    throw new ApiError(403, { code: 'FORBIDDEN', message: 'Your account does not have access to this. Ask the institute admin if you need it.' });
  }
  return user;
}
