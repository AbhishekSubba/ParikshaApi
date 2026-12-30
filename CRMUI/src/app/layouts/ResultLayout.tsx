import { useAuth } from '@/hooks/useAuth';
import { PublicLayout } from './PublicLayout';
import { StudentLayout } from './StudentLayout';

/** A result sits in the student app. For a visitor, who has no student app, it sits in the public pages. */
export function ResultLayout() {
  const { user } = useAuth();
  return user ? <StudentLayout /> : <PublicLayout padded />;
}

