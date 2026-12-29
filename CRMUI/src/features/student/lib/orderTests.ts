import type { StudentTest } from '@/types';

export type TestTab = 'all' | 'upcoming' | 'completed';

const byOpenAsc = (a: StudentTest, b: StudentTest): number => a.opensAt.localeCompare(b.opensAt);
const byOpenDesc = (a: StudentTest, b: StudentTest): number => b.opensAt.localeCompare(a.opensAt);

/**
 * The order of the test list for each tab.
 *
 * upcoming   open or coming up, soonest first
 * completed  newest result first
 * all        the one to take next, then past results newest first, then the rest of what is coming up
 */
export function orderTests(tests: StudentTest[], tab: TestTab): StudentTest[] {
  const pending = tests.filter((test) => test.status !== 'completed').sort(byOpenAsc);
  const completed = tests.filter((test) => test.status === 'completed').sort(byOpenDesc);

  if (tab === 'upcoming') return pending;
  if (tab === 'completed') return completed;

  const [next, ...later] = pending;
  return next ? [next, ...completed, ...later] : completed;
}

/** The test that should get the main button: the first one that is not finished. */
export function nextToTake(tests: StudentTest[]): StudentTest | undefined {
  return tests.filter((test) => test.status !== 'completed').sort(byOpenAsc)[0];
}
