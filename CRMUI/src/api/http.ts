import { env } from '@/config/env';
import { STORAGE_KEYS } from '@/config/constants';
import { readJson, remove, writeJson } from '@/lib/storage';
import type { ApiErrorBody, GuestSession, Session } from '@/types';
import { ApiError } from './errors';

type Method = 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE';

/**
 * Sent on window when the server no longer accepts the saved session and it could not be renewed.
 * AuthProvider listens for it and shows the sign-in page.
 */
export const SESSION_EXPIRED_EVENT = 'exams:session-expired';

function readSession(): Session | null {
  return readJson<Session | null>(STORAGE_KEYS.session, null);
}

function readGuest(): GuestSession | null {
  return readJson<GuestSession | null>(STORAGE_KEYS.guest, null);
}

function headersFor(token: string | undefined, body: unknown, isForm: boolean): Record<string, string> {
  return {
    Accept: 'application/json',
    // A form carries its own content type, with the boundary the server needs.
    ...(body !== undefined && !isForm ? { 'Content-Type': 'application/json' } : {}),
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
  };
}

async function toApiError(response: Response): Promise<ApiError> {
  const fallback: ApiErrorBody = { code: 'HTTP_ERROR', message: `The server answered with status ${response.status}.` };
  const parsed = (await response.json().catch(() => null)) as ApiErrorBody | null;
  return new ApiError(response.status, parsed?.code && parsed.message ? parsed : fallback);
}

type RefreshOutcome = Session | 'rejected' | 'unreachable';

/** One refresh at a time: a screen that makes five calls at once must not spend the same refresh token five times. */
let refreshing: Promise<RefreshOutcome> | null = null;

function refreshSession(stale: Session): Promise<RefreshOutcome> {
  refreshing ??= requestRefresh(stale).finally(() => {
    refreshing = null;
  });
  return refreshing;
}

async function requestRefresh(stale: Session): Promise<RefreshOutcome> {
  // Another tab may have renewed the session already. Its token is the good one, and using the old one again would end both.
  const saved = readSession();
  if (saved?.accessToken && saved.accessToken !== stale.accessToken) return saved;
  if (!stale.refreshToken) return 'rejected';
  try {
    const response = await fetch(`${env.apiBaseUrl}/auth/refresh`, {
      method: 'POST',
      headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken: stale.refreshToken }),
    });
    if (response.status === 401) {
      // Two tabs asked at the same moment and the other one won. Its answer is saved a moment later.
      const winner = await waitForNewerSession(stale);
      if (winner) return winner;
    }
    // Too many requests from this network. The token is still good, so the person stays signed in.
    if (response.status === 429) return 'unreachable';
    // Any other 4xx means this refresh token is finished (expired, used up or signed out). A 5xx means try again later.
    if (response.status >= 400 && response.status < 500) return 'rejected';
    if (!response.ok) return 'unreachable';
    const next = (await response.json()) as Session;
    writeJson(STORAGE_KEYS.session, next);
    return next;
  } catch {
    // The network is down. The person stays signed in and the call fails like any other offline call.
    return 'unreachable';
  }
}

/** Waits a second at most for another tab to save the session it has just renewed. */
async function waitForNewerSession(stale: Session): Promise<Session | null> {
  for (let round = 0; round < 5; round += 1) {
    const saved = readSession();
    if (saved?.accessToken && saved.accessToken !== stale.accessToken) return saved;
    await new Promise((resolve) => window.setTimeout(resolve, 200));
  }
  return null;
}

let openingGuest: Promise<GuestSession> | null = null;

/**
 * Opens or renews the session of a browser that nobody has signed in to. The server counts the papers, and the key makes it
 * recognise this browser. One call at a time, so a page with several calls does not become several visitors.
 */
export function openGuestSession(): Promise<GuestSession> {
  openingGuest ??= requestGuestSession().finally(() => {
    openingGuest = null;
  });
  return openingGuest;
}

async function requestGuestSession(): Promise<GuestSession> {
  const response = await fetch(`${env.apiBaseUrl}/guest/session`, {
    method: 'POST',
    headers: { Accept: 'application/json', 'Content-Type': 'application/json' },
    body: JSON.stringify({ key: readGuest()?.key ?? null }),
  });
  if (!response.ok) throw await toApiError(response);
  const guest = (await response.json()) as GuestSession;
  writeJson(STORAGE_KEYS.guest, guest);
  return guest;
}

/** Asks for a new session now, because the person's role has changed. Null when it could not be renewed. */
export async function renewSession(): Promise<Session | null> {
  const session = readSession();
  if (!session) return null;
  const outcome = await refreshSession(session);
  return typeof outcome === 'string' ? null : outcome;
}

function endSession(): void {
  remove(STORAGE_KEYS.session);
  window.dispatchEvent(new Event(SESSION_EXPIRED_EVENT));
}

async function send(method: Method, path: string, body?: unknown, signal?: AbortSignal, retried = false): Promise<Response> {
  const session = readSession();
  const guest = session ? null : readGuest();
  const isForm = typeof FormData !== 'undefined' && body instanceof FormData;

  const response = await fetch(`${env.apiBaseUrl}${path}`, {
    method,
    signal,
    headers: headersFor(session?.accessToken ?? guest?.accessToken, body, isForm),
    body: body === undefined ? undefined : isForm ? (body as FormData) : JSON.stringify(body),
  });

  // 401 with a saved session: the access token (15 minutes by default) ran out. Renew it once and repeat the call.
  if (response.status === 401 && session && !retried) {
    const latest = readSession();
    if (latest?.accessToken && latest.accessToken !== session.accessToken) {
      // Another call already renewed the session while this one was in flight.
      return send(method, path, body, signal, true);
    }
    const outcome = await refreshSession(session);
    if (outcome === 'rejected') {
      endSession();
    } else if (outcome !== 'unreachable') {
      return send(method, path, body, signal, true);
    }
  }

  // The same for a visitor who has not signed in: the key gives a new token for the same visitor.
  if (response.status === 401 && guest && !retried) {
    await openGuestSession();
    return send(method, path, body, signal, true);
  }

  if (!response.ok) {
    throw await toApiError(response);
  }
  return response;
}

async function request<T>(method: Method, path: string, body?: unknown, signal?: AbortSignal): Promise<T> {
  const response = await send(method, path, body, signal);
  if (response.status === 204) {
    return undefined as T;
  }
  return (await response.json()) as T;
}

/** Thin typed wrapper over fetch for the .NET REST API. Used when VITE_USE_MOCK_API=false. */
export const http = {
  get: <T>(path: string, signal?: AbortSignal) => request<T>('GET', path, undefined, signal),
  post: <T>(path: string, body?: unknown) => request<T>('POST', path, body),
  put: <T>(path: string, body?: unknown) => request<T>('PUT', path, body),
  patch: <T>(path: string, body?: unknown) => request<T>('PATCH', path, body),
  delete: <T>(path: string) => request<T>('DELETE', path),
  /** Sends a file with its fields as multipart form data. */
  postForm: <T>(path: string, form: FormData) => request<T>('POST', path, form),
  /** Reads a text file, for example a CSV export. */
  getText: async (path: string): Promise<string> => (await send('GET', path)).text(),
  /** Reads a file that needs the person's own sign-in, for example a degree. */
  getBlob: async (path: string): Promise<Blob> => (await send('GET', path)).blob(),
};
