import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { CalendarCheck, ClipboardCheck } from 'lucide-react';
import { EmptyState } from '@/components/common/EmptyState';
import { FilterChips, type FilterOption } from '@/components/common/FilterChips';
import { QueryState } from '@/components/common/QueryState';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import type { StudentTest } from '@/types';
import { nextToTake, orderTests, type TestTab } from '../lib/orderTests';
import { useSeriesTests } from '../queries';
import { TestRow } from './TestRow';

const VISIBLE_AT_FIRST = 4;

function ListSkeleton() {
  return (
    <ul aria-hidden="true" className="divide-y">
      {Array.from({ length: 4 }, (_, index) => (
        <li key={index} className="flex items-center gap-3 px-4 py-3 sm:px-5">
          <div className="flex-1 space-y-2">
            <Skeleton className="h-5 w-32" />
            <Skeleton className="h-4 w-56" />
          </div>
          <Skeleton className="h-11 w-36" />
        </li>
      ))}
    </ul>
  );
}

function TestsBody({ tests, tab }: { tests: StudentTest[]; tab: TestTab }) {
  const { t } = useTranslation();
  const [showAll, setShowAll] = useState(false);
  const ordered = orderTests(tests, tab);
  const next = nextToTake(tests);
  const visible = showAll ? ordered : ordered.slice(0, VISIBLE_AT_FIRST);

  if (ordered.length === 0) {
    return tab === 'completed' ? (
      <EmptyState icon={<ClipboardCheck />} title={t('student.tests.emptyCompletedTitle')} description={t('student.tests.emptyCompletedText')} />
    ) : (
      <EmptyState icon={<CalendarCheck />} title={t('student.tests.emptyUpcomingTitle')} description={t('student.tests.emptyUpcomingText')} />
    );
  }

  return (
    <>
      <ul className="divide-y">
        {visible.map((test) => (
          <TestRow key={test.id} test={test} isNext={test.id === next?.id} />
        ))}
      </ul>
      {ordered.length > VISIBLE_AT_FIRST ? (
        <div className="border-t p-3 text-center">
          <Button variant="ghost" onClick={() => setShowAll((current) => !current)} aria-expanded={showAll}>
            {showAll ? t('student.tests.showFewer') : t('student.tests.showAll', { count: ordered.length })}
          </Button>
        </div>
      ) : null}
    </>
  );
}

/** The tests of one bought series, with the All / Upcoming / Completed filter. */
export function TestList({ seriesId }: { seriesId: string }) {
  const { t } = useTranslation();
  const [tab, setTab] = useState<TestTab>('all');
  const query = useSeriesTests(seriesId);

  const options: FilterOption<TestTab>[] = [
    { value: 'all', label: t('student.tests.tabAll') },
    { value: 'upcoming', label: t('student.tests.tabUpcoming') },
    { value: 'completed', label: t('student.tests.tabCompleted') },
  ];

  return (
    <div className="space-y-3">
      <FilterChips label={t('student.tests.tabsLabel')} options={options} value={tab} onChange={setTab} />
      <Card className="overflow-hidden">
        <QueryState query={query} skeleton={<ListSkeleton />}>
          {(tests) => <TestsBody key={`${seriesId}-${tab}`} tests={tests} tab={tab} />}
        </QueryState>
      </Card>
    </div>
  );
}
