import { env } from '@/config/env';
import { findUserByEmail } from '@/mocks/users';
import type { Session } from '@/types';
import { ApiError } from './errors';
import { http } from './http';
import { simulate } from './mock';

/**
 * Signs in with a Google account.
 *
 * .NET: POST /api/v1/auth/google
 *   body:    { idToken: string }   (the ID token from Google Identity Services)
 *   200:     Session
 *   404:     { code: "ACCOUNT_NOT_FOUND" }  when the email is not on any student or staff record
 *
 * Local testing: with VITE_DEV_LOGIN=true this calls POST /api/v1/auth/dev-login with { email } instead. That route exists only
 * while the API runs in Development with Auth:EnableDevLogin=true. It answers with the same Session.
 *
 * The mock takes the email directly, because the demo build never contacts Google.
 */
export async function signInWithGoogle(email: string): Promise<Session> {
  if (!env.useMockApi) {
    const session = env.devLogin
      ? await http.post<Session>('/auth/dev-login', { email })
      : await http.post<Session>('/auth/google', { idToken: email });

    // The platform owner (SuperAdmin) belongs to no institute, and this app has no screens for that role yet.
    if ((session.user.role as string) === 'superadmin') {
      throw new ApiError(403, {
        code: 'PLATFORM_ROLE_NOT_SUPPORTED',
        message: 'This account is the platform owner. The platform screens are not built yet. Sign in with an institute account.',
      });
    }
    return session;
  }

  return simulate(() => {
    const user = findUserByEmail(email);
    if (!user) {
      throw new ApiError(404, {
        code: 'ACCOUNT_NOT_FOUND',
        message: 'We could not find an account for this email.',
      });
    }
    return { user, issuedAt: new Date().toISOString(), accessToken: 'mock-access-token' };
  });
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
