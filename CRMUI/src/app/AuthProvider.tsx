import { createContext, useCallback, useEffect, useMemo, useState, type ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { signInWith, renewCurrentSession, signOutOnServer, type SignInWith } from '@/api/auth.api';
import { SESSION_EXPIRED_EVENT } from '@/api/http';
import { STORAGE_KEYS } from '@/config/constants';
import { readJson, remove, writeJson } from '@/lib/storage';
import type { Session, User } from '@/types';

export interface AuthContextValue {
  user: User | null;
  /** Signs in with Google's token, or with an email where that is allowed. Someone new joins as a student. */
  signIn: (identity: SignInWith) => Promise<User>;
  signOut: () => void;
  /** Reads the person's role again, for example after an application to teach was answered. */
  renew: () => Promise<void>;
}

export const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  const [session, setSession] = useState<Session | null>(() => readJson<Session | null>(STORAGE_KEYS.session, null));

  const signIn = useCallback(async (identity: SignInWith): Promise<User> => {
    const next = await signInWith(identity);
    writeJson(STORAGE_KEYS.session, next);
    // What was read before belongs to nobody or to someone else.
    queryClient.clear();
    setSession(next);
    return next.user;
  }, [queryClient]);

  const renew = useCallback(async (): Promise<void> => {
    const next = await renewCurrentSession().catch(() => null);
    if (next) setSession(next);
  }, []);

  const signOut = useCallback((): void => {
    // Tell the server first (it needs the refresh token that is about to be removed). A failure changes nothing for the person.
    void signOutOnServer(readJson<Session | null>(STORAGE_KEYS.session, null)).catch(() => undefined);
    remove(STORAGE_KEYS.session);
    setSession(null);
    // Drop cached data so the next person on this browser never sees it.
    queryClient.clear();
  }, [queryClient]);

  // The API stopped accepting the saved session and it could not be renewed: back to the sign-in page.
  useEffect(() => {
    const onExpired = (): void => {
      setSession(null);
      queryClient.clear();
    };
    // Signing out or in in another tab counts for this one too.
    const onStorage = (event: StorageEvent): void => {
      if (event.key !== STORAGE_KEYS.session) return;
      const saved = readJson<Session | null>(STORAGE_KEYS.session, null);
      setSession((current) => {
        if (current?.user.id !== saved?.user.id) queryClient.clear();
        return saved;
      });
    };
    window.addEventListener(SESSION_EXPIRED_EVENT, onExpired);
    window.addEventListener('storage', onStorage);
    return () => {
      window.removeEventListener(SESSION_EXPIRED_EVENT, onExpired);
      window.removeEventListener('storage', onStorage);
    };
  }, [queryClient]);

  const value = useMemo<AuthContextValue>(() => ({ user: session?.user ?? null, signIn, signOut, renew }), [session, signIn, signOut, renew]);

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
