import type { ReactNode } from 'react';
import { Navigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ErrorState } from '@/components/common/ErrorState';
import { useGuest } from '@/features/guest/queries';
import { useAuth } from '@/hooks/useAuth';
import { homePathFor } from './guards';
import { RouteLoading } from './RouteLoading';

/** Gives a browser that nobody signed in to its visitor session before the screen makes its first call. */
function Guest({ children }: { children: ReactNode }) {
  const { t } = useTranslation();
  const guest = useGuest();
  if (guest.isPending) return <RouteLoading />;
  if (guest.isError) return <ErrorState error={guest.error} title={t('guest.openFailed')} onRetry={() => void guest.refetch()} />;
  return <>{children}</>;
}

/** The exam screens: for a student, and for a visitor who has not signed in. Staff go to their own home page. */
export function StudentOrGuest({ children }: { children: ReactNode }) {
  const { user } = useAuth();
  if (!user) return <Guest>{children}</Guest>;
  if (user.role !== 'student') return <Navigate to={homePathFor(user.role)} replace />;
  return <>{children}</>;
}
