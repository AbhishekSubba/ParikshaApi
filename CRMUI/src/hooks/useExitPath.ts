import { paths } from '@/app/paths';
import { useAuth } from './useAuth';

/** Where "back" leads from the exam screens: a student's own tests, or the free papers for a visitor who has not signed in. */
export function useExitPath(): string {
  const { user } = useAuth();
  return user ? paths.student.mySeries : paths.previousYearPapers;
}
