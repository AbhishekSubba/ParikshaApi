import { useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Trophy } from 'lucide-react';
import { EmptyState } from '@/components/common/EmptyState';
import { FilterChips, type FilterOption } from '@/components/common/FilterChips';
import { PageHeader } from '@/components/common/PageHeader';
import { QueryState } from '@/components/common/QueryState';
import { Card } from '@/components/ui/card';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { Skeleton } from '@/components/ui/skeleton';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import type { LeaderboardScope } from '@/types';
import { LeaderboardBody } from './components/LeaderboardBody';
import { useCompletedTests, useLeaderboard } from './queries';

const scopes: readonly LeaderboardScope[] = ['all-india', 'my-batch', 'my-city'];

function isScope(value: string | null): value is LeaderboardScope {
  return value !== null && (scopes as readonly string[]).includes(value);
}

function BodySkeleton() {
  return (
    <div aria-hidden="true" className="space-y-4">
      <div className="grid gap-3 sm:grid-cols-2">
        <Skeleton className="h-28 rounded-2xl" />
        <Skeleton className="h-28 rounded-2xl" />
      </div>
      <Skeleton className="h-56 rounded-2xl" />
    </div>
  );
}

/** Loads the ranking for the chosen test and ranking group. It sits below the pickers, so they stay on screen while it loads. */
function Ranking({ testId, scope }: { testId: string; scope: LeaderboardScope }) {
  const { t } = useTranslation();
  const query = useLeaderboard(testId, scope);

  return (
    <QueryState query={query} skeleton={<BodySkeleton />}>
      {(view) => <LeaderboardBody view={view} scopeLabel={t(`student.leaderboard.scope.${scope}`)} />}
    </QueryState>
  );
}

export function LeaderboardPage() {
  const { t } = useTranslation();
  const [params, setParams] = useSearchParams();
  const testsQuery = useCompletedTests();
  useDocumentTitle(t('student.leaderboard.title'));

  const scopeParam = params.get('scope');
  const scope: LeaderboardScope = isScope(scopeParam) ? scopeParam : 'all-india';

  function update(next: { test?: string; scope?: LeaderboardScope }): void {
    const merged = new URLSearchParams(params);
    if (next.test) merged.set('test', next.test);
    if (next.scope) merged.set('scope', next.scope);
    setParams(merged, { replace: true });
  }

  const scopeOptions: FilterOption<LeaderboardScope>[] = scopes.map((value) => ({ value, label: t(`student.leaderboard.scope.${value}`) }));

  return (
    <div className="space-y-4">
      <PageHeader title={t('student.leaderboard.title')} />

      <QueryState
        query={testsQuery}
        skeleton={<Skeleton className="h-24 rounded-2xl" />}
        isEmpty={(tests) => tests.length === 0}
        empty={
          <Card>
            <EmptyState icon={<Trophy />} title={t('student.leaderboard.emptyTitle')} description={t('student.leaderboard.emptyText')} />
          </Card>
        }
      >
        {(tests) => {
          const wanted = params.get('test');
          const selected = tests.find((test) => test.id === wanted) ?? tests[0];
          if (!selected) return null;

          return (
            <div className="space-y-4">
              <div className="space-y-1.5">
                <Label htmlFor="leaderboard-test">{t('student.leaderboard.testLabel')}</Label>
                <Select id="leaderboard-test" value={selected.id} onChange={(event) => update({ test: event.target.value })}>
                  {tests.map((test) => (
                    <option key={test.id} value={test.id}>
                      {test.seriesLabel} · {test.name}
                    </option>
                  ))}
                </Select>
              </div>

              <FilterChips label={t('student.leaderboard.scopeLabel')} options={scopeOptions} value={scope} onChange={(next) => update({ scope: next })} />

              <Ranking key={`${selected.id}-${scope}`} testId={selected.id} scope={scope} />
            </div>
          );
        }}
      </QueryState>
    </div>
  );
}
