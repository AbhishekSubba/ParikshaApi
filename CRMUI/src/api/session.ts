import { STORAGE_KEYS } from '@/config/constants';
import { readJson } from '@/lib/storage';
import type { Session, User } from '@/types';
import { ApiError } from './errors';

/** The signed-in person, for mock API functions that act "as me". The real API reads this from the access token. */
export function currentUser(): User {
  const session = readJson<Session | null>(STORAGE_KEYS.session, null);
  if (!session) {
    throw new ApiError(401, { code: 'NOT_SIGNED_IN', message: 'Please sign in to continue.' });
  }
  return session.user;
}

/** The same for the exam screens, which a visitor may use without signing in. Null means a visitor. */
export function currentTaker(): User | null {
  return readJson<Session | null>(STORAGE_KEYS.session, null)?.user ?? null;
}
