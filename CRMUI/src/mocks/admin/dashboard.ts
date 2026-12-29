import { paths } from '@/app/paths';
import { totalMissing } from '@/lib/testRules';
import type { AdminDashboardData, AttemptsPerDay, AttentionItem } from '@/types';
import { istAt } from '../dates';
import { daysFromToday } from './dates';
import { allStudents } from './people';
import { overlay } from './store';
import { allTests, upcomingRows } from './tests';

/** Test attempts on each of the last 14 days, as on the design board. */
const attemptsLast14Days = [1820, 2140, 1960, 2310, 2480, 3120, 3560, 2210, 2050, 2290, 2410, 2630, 3340, 3890];

/** Students who joined this month before anyone is added in this browser. */
const JOINED_THIS_MONTH = 312;
const REPORTED_QUESTIONS = 23;

function attention(): AttentionItem[] {
  const items: AttentionItem[] = [];
  const failedRows = overlay().lastImportErrorRows;
  if (failedRows > 0) {
    items.push({ id: 'att-import', kind: 'import-errors', count: failedRows, to: paths.admin.questionImport });
  }
  items.push({ id: 'att-reports', kind: 'reported-questions', count: REPORTED_QUESTIONS, to: paths.admin.questions });

  // The test that opens soonest and is not finished.
  const incomplete = allTests()
    .filter((record) => (record.status === 'draft' || record.status === 'scheduled') && record.draft.opensAt !== null && totalMissing(record.draft.sections) > 0)
    .sort((a, b) => new Date(a.draft.opensAt ?? 0).getTime() - new Date(b.draft.opensAt ?? 0).getTime())[0];
  if (incomplete) {
    const worst = incomplete.draft.sections.find((section) => section.questionIds.length < section.questionCount);
    items.push({
      id: `att-incomplete-${incomplete.id}`,
      kind: 'test-incomplete',
      count: totalMissing(incomplete.draft.sections),
      subject: incomplete.draft.name,
      ...(worst ? { section: worst.name } : {}),
      ...(incomplete.draft.opensAt ? { opensAt: incomplete.draft.opensAt } : {}),
      to: paths.admin.testBuilder(incomplete.id),
    });
  }

  const drafts = allTests().filter((record) => record.status === 'draft');
  const latest = [...drafts].sort((a, b) => b.updatedAt.localeCompare(a.updatedAt))[0];
  if (latest) {
    items.push({ id: 'att-drafts', kind: 'draft-tests', count: drafts.length, subject: latest.updatedBy, to: `${paths.admin.tests}?status=draft` });
  }
  return items;
}

export function dashboardData(): AdminDashboardData {
  const weekStart = new Date(istAt(0, 0)).getTime();
  const weekEnd = new Date(istAt(7, 0)).getTime();
  const thisWeek = allTests().filter((record) => {
    if (record.status === 'live') return true;
    if (record.status !== 'scheduled' || !record.draft.opensAt) return false;
    const opens = new Date(record.draft.opensAt).getTime();
    return opens >= weekStart && opens < weekEnd;
  });
  const live = thisWeek.filter((record) => record.status === 'live').length;

  const attemptsPerDay: AttemptsPerDay[] = attemptsLast14Days.map((attempts, index) => ({ date: daysFromToday(index - 13), attempts }));

  return {
    activeStudents: allStudents().length,
    joinedThisMonth: JOINED_THIS_MONTH + overlay().students.created.length,
    testsThisWeek: thisWeek.length,
    liveNow: live,
    scheduled: thisWeek.length - live,
    attemptRate: 78,
    attemptRateChange: 3,
    revenueThisMonth: 684300,
    newEnrolments: 214,
    upcomingTests: upcomingRows(5),
    attention: attention(),
    attemptsPerDay,
  };
}

