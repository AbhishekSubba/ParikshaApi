import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { CalendarCheck, Flame, GraduationCap, Percent } from 'lucide-react';
import { paths } from '@/app/paths';
import { EmptyState } from '@/components/common/EmptyState';
import { QueryState } from '@/components/common/QueryState';
import { StatCard } from '@/components/common/StatCard';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useAuth } from '@/hooks/useAuth';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import type { StudentDashboard } from '@/types';
import { NextTestCard } from './components/NextTestCard';
import { PercentileTrend } from './components/PercentileTrend';
import { ResumeCard } from './components/ResumeCard';
import { SeriesProgressCard } from './components/SeriesProgressCard';
import { useDashboard } from './queries';

function DashboardSkeleton() {
  return (
    <div aria-hidden="true" className="space-y-4">
      <Skeleton className="h-40 rounded-2xl" />
      <div className="grid grid-cols-3 gap-3">
        <Skeleton className="h-24 rounded-2xl" />
        <Skeleton className="h-24 rounded-2xl" />
        <Skeleton className="h-24 rounded-2xl" />
      </div>
      <div className="grid gap-4 lg:grid-cols-2">
        <Skeleton className="h-44 rounded-2xl" />
        <Skeleton className="h-56 rounded-2xl" />
      </div>
    </div>
  );
}

function DashboardBody({ data }: { data: StudentDashboard }) {
  const { t } = useTranslation();
  const { stats } = data;

  return (
    <div className="space-y-4">
      {data.nextTest ? (
        <NextTestCard test={data.nextTest} />
      ) : (
        <Card>
          <EmptyState
            icon={<CalendarCheck />}
            title={t('student.dashboard.noNextTitle')}
            description={t('student.dashboard.noNextText')}
            action={
              <Button asChild variant="secondary">
                <Link to={paths.student.bookmarks}>{t('nav.saved')}</Link>
              </Button>
            }
          />
        </Card>
      )}

      <div className="grid grid-cols-3 gap-3">
        <StatCard label={t('student.dashboard.testsTaken')} value={String(stats.testsTaken)} icon={<GraduationCap />} />
        <StatCard
          label={t('student.dashboard.avgPercentile')}
          value={stats.avgPercentile === null ? '–' : stats.avgPercentile.toFixed(1)}
          icon={<Percent />}
        />
        <StatCard label={t('student.dashboard.dayStreak')} value={String(stats.dayStreak)} icon={<Flame />} />
      </div>

      <div className="grid gap-4 lg:grid-cols-2">
        <div className="space-y-4">
          {data.resume ? <ResumeCard resume={data.resume} /> : null}

          <Card className="space-y-3 p-4 sm:p-5">
            <h2 className="text-base font-bold">{t('student.dashboard.mySeries')}</h2>
            {data.series.length === 0 ? (
              <EmptyState
                title={t('student.dashboard.noSeriesTitle')}
                description={t('student.dashboard.noSeriesText')}
                action={
                  <Button asChild>
                    <Link to={paths.seriesList}>{t('student.dashboard.browse')}</Link>
                  </Button>
                }
              />
            ) : (
              <ul className="space-y-3">
                {data.series.map((series) => (
                  <li key={series.id}>
                    <SeriesProgressCard series={series} openTo={`${paths.student.mySeries}?series=${series.id}`} />
                  </li>
                ))}
              </ul>
            )}
          </Card>
        </div>

        <PercentileTrend points={data.percentileTrend} change={data.percentileChange} />
      </div>
    </div>
  );
}

export function DashboardPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const query = useDashboard();
  useDocumentTitle(t('nav.home'));

  return (
    <div className="space-y-4">
      <h1 className="text-2xl font-bold leading-8">{t('student.dashboard.greeting', { name: user?.name ?? '' })}</h1>
      <QueryState query={query} skeleton={<DashboardSkeleton />}>
        {(data) => <DashboardBody data={data} />}
      </QueryState>
    </div>
  );
}
