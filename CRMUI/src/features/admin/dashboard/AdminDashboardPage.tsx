import { useMemo } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Activity, ClipboardList, IndianRupee, Plus, Users } from 'lucide-react';
import { paths } from '@/app/paths';
import { PageHeader } from '@/components/common/PageHeader';
import { QueryState } from '@/components/common/QueryState';
import { StatCard } from '@/components/common/StatCard';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { useAuth } from '@/hooks/useAuth';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { INSTITUTE_NAME } from '@/config/constants';
import { formatINR, formatNumber, formatPercent } from '@/lib/format';
import type { AdminDashboardData } from '@/types';
import { useAdminDashboard } from '../queries';
import { AttemptsChart } from './components/AttemptsChart';
import { AttentionList } from './components/AttentionList';
import { UpcomingTests } from './components/UpcomingTests';
import { dayPartOf, firstName, longDate } from './lib/dayText';

function DashboardSkeleton() {
  return (
    <div aria-hidden="true" className="space-y-4">
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {Array.from({ length: 4 }, (_, index) => (
          <Skeleton key={index} className="h-28 rounded-2xl" />
        ))}
      </div>
      <div className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_minmax(0,380px)]">
        <Skeleton className="h-72 rounded-2xl" />
        <Skeleton className="h-72 rounded-2xl" />
      </div>
      <Skeleton className="h-64 rounded-2xl" />
    </div>
  );
}

function Stats({ data }: { data: AdminDashboardData }) {
  const { t } = useTranslation();

  const change = data.attemptRateChange;
  const rateHint =
    change > 0
      ? t('admin.dashboard.stat.rateUp', { count: Math.round(change) })
      : change < 0
        ? t('admin.dashboard.stat.rateDown', { count: Math.round(Math.abs(change)) })
        : t('admin.dashboard.stat.rateSame');

  return (
    <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
      <StatCard
        label={t('admin.dashboard.stat.students')}
        value={formatNumber(data.activeStudents)}
        hint={t('admin.dashboard.stat.joined', { count: data.joinedThisMonth, formatted: formatNumber(data.joinedThisMonth) })}
        icon={<Users />}
      />
      <StatCard
        label={t('admin.dashboard.stat.tests')}
        value={formatNumber(data.testsThisWeek)}
        hint={t('admin.dashboard.stat.testsHint', { live: data.liveNow, scheduled: data.scheduled })}
        icon={<ClipboardList />}
      />
      <StatCard
        label={t('admin.dashboard.stat.rate')}
        value={formatPercent(data.attemptRate)}
        hint={rateHint}
        tone={change > 0 ? 'success' : change < 0 ? 'danger' : 'default'}
        icon={<Activity />}
      />
      <StatCard
        label={t('admin.dashboard.stat.revenue')}
        value={formatINR(data.revenueThisMonth)}
        hint={t('admin.dashboard.stat.enrolments', { count: data.newEnrolments, formatted: formatNumber(data.newEnrolments) })}
        icon={<IndianRupee />}
      />
    </div>
  );
}

export function AdminDashboardPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  useDocumentTitle(t('nav.dashboard'));

  const query = useAdminDashboard();
  const now = useMemo(() => new Date(), []);
  const name = user ? firstName(user.name) : '';

  return (
    <div className="space-y-4">
      <PageHeader
        title={name ? t(`admin.dashboard.greeting.${dayPartOf(now)}`, { name }) : t('nav.dashboard')}
        description={t('admin.dashboard.subtitle', { date: longDate(now), institute: INSTITUTE_NAME })}
        actions={
          <>
            <Button asChild variant="secondary">
              <Link to={paths.admin.questionNew}>
                <Plus aria-hidden="true" />
                {t('admin.dashboard.addQuestion')}
              </Link>
            </Button>
            <Button asChild>
              <Link to={paths.admin.testNew}>
                <Plus aria-hidden="true" />
                {t('admin.tests.create')}
              </Link>
            </Button>
          </>
        }
      />

      <QueryState query={query} skeleton={<DashboardSkeleton />}>
        {(data) => (
          <div className="space-y-4">
            <Stats data={data} />
            <div className="grid items-start gap-4 xl:grid-cols-[minmax(0,1fr)_minmax(0,380px)]">
              <UpcomingTests tests={data.upcomingTests} />
              <AttentionList items={data.attention} />
            </div>
            <AttemptsChart days={data.attemptsPerDay} />
          </div>
        )}
      </QueryState>
    </div>
  );
}
