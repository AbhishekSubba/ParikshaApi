import { useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { EmptyState } from '@/components/common/EmptyState';
import { FilterChips } from '@/components/common/FilterChips';
import { PageHeader } from '@/components/common/PageHeader';
import { QueryState } from '@/components/common/QueryState';
import { Button } from '@/components/ui/button';
import { getExamPreset, isExamFamily } from '@/config/exams';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import type { ExamFamily, SeriesKind, TestSeries } from '@/types';
import { ExamFilter } from './components/ExamFilter';
import { SeriesCard } from './components/SeriesCard';
import { SeriesCardSkeleton } from './components/SeriesCardSkeleton';
import { useSeriesList } from './queries';

function SeriesGrid({ items }: { items: TestSeries[] }) {
  return (
    <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
      {items.map((series) => (
        <li key={series.id}>
          <SeriesCard series={series} />
        </li>
      ))}
    </ul>
  );
}

export function SeriesListPage() {
  const { t } = useTranslation();
  const [params, setParams] = useSearchParams();
  const examParam = params.get('exam');
  // The chosen exam lives in the address, so a filtered list can be shared or reloaded.
  const family: ExamFamily | null = isExamFamily(examParam) ? examParam : null;
  const kindParam = params.get('kind');
  const kind: SeriesKind | 'all' = kindParam === 'previous-year' || kindParam === 'test-series' ? kindParam : 'all';
  const query = useSeriesList();
  useDocumentTitle(t('public.series.title'));

  function change(next: { family?: ExamFamily | null; kind?: SeriesKind | 'all' }): void {
    const exam = next.family === undefined ? family : next.family;
    const chosen = next.kind ?? kind;
    setParams({ ...(exam ? { exam } : {}), ...(chosen !== 'all' ? { kind: chosen } : {}) }, { replace: true });
  }

  return (
    <div className="mx-auto max-w-6xl space-y-5 px-4 py-7">
      <PageHeader title={t('public.series.title')} description={t('public.series.subtitle')} />
      <FilterChips<SeriesKind | 'all'>
        label={t('public.series.kindFilter')}
        value={kind}
        onChange={(next) => change({ kind: next })}
        options={[
          { value: 'all', label: t('public.series.kind.all') },
          { value: 'previous-year', label: t('public.series.kind.previous-year') },
          { value: 'test-series', label: t('public.series.kind.test-series') },
        ]}
      />
      <ExamFilter value={family} onChange={(next) => change({ family: next })} />

      <QueryState
        query={query}
        skeleton={
          <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
            {Array.from({ length: 6 }, (_, index) => (
              <li key={index}>
                <SeriesCardSkeleton />
              </li>
            ))}
          </ul>
        }
      >
        {(all) => {
          const visible = all.filter((series) => (!family || getExamPreset(series.exam).family === family) && (kind === 'all' || series.kind === kind));
          if (visible.length === 0) {
            return (
              <EmptyState
                title={t('public.series.emptyTitle')}
                description={t('public.series.emptyDescription')}
                action={
                  family || kind !== 'all' ? (
                    <Button variant="secondary" onClick={() => change({ family: null, kind: 'all' })}>
                      {t('public.series.showAll')}
                    </Button>
                  ) : undefined
                }
              />
            );
          }
          return (
            <>
              <p className="text-sm text-muted-foreground" aria-live="polite">
                {t('public.series.resultCount', { count: visible.length })}
              </p>
              <SeriesGrid items={visible} />
            </>
          );
        }}
      </QueryState>
    </div>
  );
}
