import type { ReactNode } from 'react';
import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { useAuth } from '@/hooks/useAuth';
import type { Role } from '@/types';
import { paths } from './paths';

/** Where each role lands after signing in. */
export function homePathFor(role: Role): string {
  switch (role) {
    case 'superadmin':
      return paths.platform.overview;
    case 'student':
      return paths.student.dashboard;
    case 'applicant':
      return paths.teach;
    case 'counsellor':
      return paths.crm.leads;
    case 'accounts':
      return paths.crm.fees;
    case 'teacher':
    case 'admin':
      return paths.admin.dashboard;
  }
}

/** Sends people who are not signed in to the login page, and brings them back here afterwards. */
export function RequireAuth({ children }: { children?: ReactNode }) {
  const { user } = useAuth();
  const location = useLocation();

  if (!user) {
    return <Navigate to={paths.login} replace state={{ from: location.pathname + location.search }} />;
  }
  return <>{children ?? <Outlet />}</>;
}

/** Only lets the listed roles through. Everyone else goes to their own home page. */
export function RequireRole({ roles, children }: { roles: readonly Role[]; children?: ReactNode }) {
  const { user } = useAuth();
  const location = useLocation();

  if (!user) {
    return <Navigate to={paths.login} replace state={{ from: location.pathname + location.search }} />;
  }
  if (!roles.includes(user.role)) {
    return <Navigate to={homePathFor(user.role)} replace />;
  }
  return <>{children ?? <Outlet />}</>;
}

/** Reads the page a person tried to open before RequireAuth sent them to the login page. */
function readFrom(state: unknown): string | null {
  if (typeof state !== 'object' || state === null || !('from' in state)) return null;
  const from = (state as { from: unknown }).from;
  // Only same-site paths, so a crafted link can never send someone to another website.
  if (typeof from !== 'string' || !from.startsWith('/') || from.startsWith('//')) return null;
  return from;
}

/** The login page is pointless for someone already signed in. They go back to where they were headed, or to their home page. */
export function RedirectIfAuthed({ children }: { children: ReactNode }) {
  const { user } = useAuth();
  const location = useLocation();
  if (user) {
    return <Navigate to={readFrom(location.state) ?? homePathFor(user.role)} replace />;
  }
  return <>{children}</>;
}
