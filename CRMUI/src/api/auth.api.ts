import { STORAGE_KEYS } from '@/config/constants';
import { env } from '@/config/env';
import { readJson, writeJson } from '@/lib/storage';
import { findOrCreateUser, withApplication } from '@/mocks/users';
import type { Session } from '@/types';
import { http, renewSession } from './http';
import { simulate } from './mock';

/** How somebody proves who they are: Google's ID token, or only an email where the development login or the mock is on. */
export type SignInWith = { idToken: string } | { email: string };

/**
 * Signs in. An email that is not known yet joins as a student.
 *
 * .NET: POST /api/v1/auth/google
 *   body:    { idToken: string }   (the ID token from Google Identity Services)
 *   200:     Session
 *
 * Local testing: with VITE_DEV_LOGIN=true an email goes to POST /api/v1/auth/dev-login instead. That route exists only while the API runs
 * in Development with Auth:EnableDevLogin=true. It answers with the same Session.
 *
 * The mock takes the email directly, because the demo build never contacts Google.
 */
export async function signInWith(identity: SignInWith): Promise<Session> {
  if (!env.useMockApi) {
    return 'idToken' in identity ? http.post<Session>('/auth/google', identity) : http.post<Session>('/auth/dev-login', identity);
  }

  return simulate(() => ({
    user: findOrCreateUser('email' in identity ? identity.email : ''),
    issuedAt: new Date().toISOString(),
    accessToken: 'mock-access-token',
  }));
}

/**
 * Ends the session on the server, so the refresh token cannot be used again. The browser forgets the session either way,
 * so a failure here is ignored by the caller.
 *
 * .NET: POST /api/v1/auth/logout
 *   body:    { refreshToken: string }
 *   204
 */
export async function signOutOnServer(session: Session | null): Promise<void> {
  if (env.useMockApi || !session?.refreshToken) return;
  await http.post<void>('/auth/logout', { refreshToken: session.refreshToken });
}

/**
 * The session with the person's role as it is now, for example after an application to teach was approved.
 *
 * .NET: POST /api/v1/auth/refresh
 */
export async function renewCurrentSession(): Promise<Session | null> {
  if (!env.useMockApi) return renewSession();
  return simulate(() => {
    const session = readJson<Session | null>(STORAGE_KEYS.session, null);
    if (!session) return null;
    const next: Session = { ...session, user: withApplication(session.user) };
    writeJson(STORAGE_KEYS.session, next);
    return next;
  });
}
