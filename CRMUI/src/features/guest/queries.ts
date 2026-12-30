import { useQuery } from '@tanstack/react-query';
import { openGuest } from '@/api/guest.api';
import { useAuth } from '@/hooks/useAuth';

export const guestKeys = { session: ['guest', 'session'] as const };

/** The visitor session of this browser, with how many papers it has used. Off while somebody is signed in. */
export function useGuest() {
  const { user } = useAuth();
  return useQuery({ queryKey: guestKeys.session, queryFn: openGuest, enabled: !user, staleTime: 60_000, refetchOnWindowFocus: false });
}
