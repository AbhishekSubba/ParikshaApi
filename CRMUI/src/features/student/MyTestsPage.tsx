import { Link, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { BookOpen } from 'lucide-react';
import { paths } from '@/app/paths';
import { EmptyState } from '@/components/common/EmptyState';
import { PageHeader } from '@/components/common/PageHeader';
import { QueryState } from '@/components/common/QueryState';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Progress } from '@/components/ui/progress';
import { Skeleton } from '@/components/ui/skeleton';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { formatDate } from '@/lib/format';
import type { EnrolledSeries } from '@/types';
import { SeriesProgressCard } from './components/SeriesProgressCard';
import { TestList } from './components/TestList';
import { useEnrolledSeries } from './queries';

function PageSkeleton() {
  return (
    <div aria-hidden="true" className="space-y-4">
      <Skeleton className="h-28 rounded-2xl" />
      <Skeleton className="h-11 w-72" />
      <Skeleton className="h-64 rounded-2xl" />
    </div>
  );
}

function SelectedSeries({ series }: { series: EnrolledSeries }) {
  const { t } = useTranslation();
  const percent = series.totalTests === 0 ? 0 : (series.completedTests / series.totalTests) * 100;

  return (
    <div className="space-y-4">
      <Card className="space-y-2 p-4 sm:p-5">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h2 className="text-lg font-bold">{series.name}</h2>
          <p className="tabular text-sm font-semibold">{t('student.tests.done', { done: series.completedTests, total: series.totalTests })}</p>
        </div>
        <Progress value={percent} label={t('student.dashboard.progressLabel', { name: series.name })} />
        <p className="text-sm text-muted-foreground">
          {t('student.tests.validTill', { date: formatDate(series.validTill) })}
          {series.avgPercentile === null ? '' : ` · ${t('student.tests.avgPercentile', { value: series.avgPercentile.toFixed(1) })}`}
        </p>
      </Card>

      {/* The key makes the filter and the "show all" state start fresh for each series. */}
      <TestList key={series.id} seriesId={series.id} />
    </div>
  );
}

export function MyTestsPage() {
  const { t } = useTranslation();
  const [params] = useSearchParams();
  const query = useEnrolledSeries();
  useDocumentTitle(t('student.tests.title'));

  return (
    <div className="space-y-4">
      <PageHeader title={t('student.tests.title')} />

      <QueryState
        query={query}
        skeleton={<PageSkeleton />}
        isEmpty={(list) => list.length === 0}
        empty={
          <Card>
            <EmptyState
              icon={<BookOpen />}
              title={t('student.tests.noSeriesTitle')}
              description={t('student.tests.noSeriesText')}
              action={
                <Button asChild>
                  <Link to={paths.seriesList}>{t('student.dashboard.browse')}</Link>
                </Button>
              }
            />
          </Card>
        }
      >
        {(list) => {
          // The chosen series lives in the address, so the Dashboard can link straight to one.
          const wanted = params.get('series');
          const selected = list.find((series) => series.id === wanted) ?? list[0];
          if (!selected) return null;
          const others = list.filter((series) => series.id !== selected.id);

          return (
            <div className="space-y-6">
              <SelectedSeries series={selected} />

              {others.length > 0 ? (
                <section aria-labelledby="other-series" className="space-y-3">
                  <h2 id="other-series" className="text-base font-bold">
                    {t('student.tests.otherSeries')}
                  </h2>
                  <ul className="space-y-3">
                    {others.map((series) => (
                      <li key={series.id}>
                        <SeriesProgressCard series={series} openTo={`${paths.student.mySeries}?series=${series.id}`} />
                      </li>
                    ))}
                  </ul>
                </section>
              ) : null}

              <Card className="flex flex-wrap items-center justify-between gap-3 p-4 sm:p-5">
                <div>
                  <p className="font-bold">{t('student.tests.moreTitle')}</p>
                  <p className="text-sm text-muted-foreground">{t('student.tests.moreText')}</p>
                </div>
                <Button asChild variant="secondary">
                  <Link to={paths.seriesList}>{t('student.dashboard.browse')}</Link>
                </Button>
              </Card>
            </div>
          );
        }}
      </QueryState>
    </div>
  );
}
