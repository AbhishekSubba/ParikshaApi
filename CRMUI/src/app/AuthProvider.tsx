import { createContext, useCallback, useEffect, useMemo, useState, type ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { signInWithGoogle, signOutOnServer } from '@/api/auth.api';
import { SESSION_EXPIRED_EVENT } from '@/api/http';
import { STORAGE_KEYS } from '@/config/constants';
import { readJson, remove, writeJson } from '@/lib/storage';
import type { Session, User } from '@/types';

export interface AuthContextValue {
  user: User | null;
  /** Signs in with a Google account email. Throws ApiError with code ACCOUNT_NOT_FOUND if the email is unknown. */
  signIn: (email: string) => Promise<User>;
  signOut: () => void;
}

export const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient();
  const [session, setSession] = useState<Session | null>(() => readJson<Session | null>(STORAGE_KEYS.session, null));

  const signIn = useCallback(async (email: string): Promise<User> => {
    const next = await signInWithGoogle(email);
    writeJson(STORAGE_KEYS.session, next);
    setSession(next);
    return next.user;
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
    window.addEventListener(SESSION_EXPIRED_EVENT, onExpired);
    return () => window.removeEventListener(SESSION_EXPIRED_EVENT, onExpired);
  }, [queryClient]);

  const value = useMemo<AuthContextValue>(() => ({ user: session?.user ?? null, signIn, signOut }), [session, signIn, signOut]);

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}
