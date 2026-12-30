import { STORAGE_KEYS } from '@/config/constants';
import { env } from '@/config/env';
import { readJson, writeJson } from '@/lib/storage';
import { guestPapersUsed, GUEST_LIMIT } from '@/mocks/attempt';
import type { GuestSession } from '@/types';
import { openGuestSession } from './http';
import { simulate } from './mock';

/**
 * Opens or renews the session of a browser that nobody has signed in to, so it can take previous-year papers.
 * The server counts the papers. The key it gives is kept in this browser, which is what "per browser" means.
 *
 * .NET: POST /api/v1/guest/session
 *   body: { key: string | null }   the key of the last answer
 *   200:  GuestSession
 */
export async function openGuest(): Promise<GuestSession> {
  if (!env.useMockApi) return openGuestSession();
  return simulate(() => {
    const saved = readJson<GuestSession | null>(STORAGE_KEYS.guest, null);
    const guest: GuestSession = {
      key: saved?.key ?? `mock-${Date.now().toString(36)}`,
      accessToken: 'mock-guest-token',
      accessTokenExpiresAt: new Date(Date.now() + 15 * 60_000).toISOString(),
      used: guestPapersUsed(),
      limit: GUEST_LIMIT,
    };
    writeJson(STORAGE_KEYS.guest, guest);
    return guest;
  });
}
