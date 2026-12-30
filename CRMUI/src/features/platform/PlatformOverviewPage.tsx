import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { paths } from '@/app/paths';
import { PageHeader } from '@/components/common/PageHeader';
import { QueryState } from '@/components/common/QueryState';
import { StatCard } from '@/components/common/StatCard';
import { Skeleton } from '@/components/ui/skeleton';
import { APP_NAME } from '@/config/constants';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { formatNumber } from '@/lib/format';
import type { PlatformOverview } from '@/types';
import { usePlatformOverview } from './queries';

type CountKey = keyof PlatformOverview;

const groups: { id: string; items: { key: CountKey; to: string; urgent?: boolean }[] }[] = [
  {
    id: 'waiting',
    items: [
      { key: 'teacherApplications', to: paths.crm.staff, urgent: true },
      { key: 'testsToCheck', to: `${paths.admin.tests}?status=to-check`, urgent: true },
      { key: 'testsApproved', to: `${paths.admin.tests}?status=approved` },
      { key: 'openLeads', to: paths.crm.leads },
    ],
  },
  {
    id: 'people',
    items: [
      { key: 'students', to: paths.admin.students },
      { key: 'studentsThisWeek', to: paths.admin.students },
      { key: 'guestsThisWeek', to: paths.seriesList },
      { key: 'admins', to: paths.crm.staff },
      { key: 'teachers', to: paths.crm.staff },
      { key: 'counsellors', to: paths.crm.staff },
      { key: 'accounts', to: paths.crm.staff },
    ],
  },
  {
    id: 'content',
    items: [
      { key: 'testSeries', to: paths.admin.series },
      { key: 'previousYearSeries', to: paths.admin.series },
      { key: 'testsLive', to: `${paths.admin.tests}?status=live` },
      { key: 'testsScheduled', to: `${paths.admin.tests}?status=scheduled` },
      { key: 'testsDraft', to: `${paths.admin.tests}?status=draft` },
      { key: 'questions', to: paths.admin.questions },
      { key: 'attemptsThisWeek', to: paths.admin.analytics },
    ],
  },
];

/** The super admin's home: the whole platform in numbers, each one a way to the screen behind it. */
export function PlatformOverviewPage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.overview'));
  const query = usePlatformOverview();

  return (
    <div className="space-y-5">
      <PageHeader title={t('nav.overview')} description={t('platform.overview.description', { app: APP_NAME })} />
      <QueryState query={query} skeleton={<Skeleton className="h-96 rounded-2xl" />}>
        {(data) => (
          <div className="space-y-5">
            {groups.map((group) => (
              <section key={group.id} aria-labelledby={`overview-${group.id}`} className="space-y-2">
                <h2 id={`overview-${group.id}`} className="text-base font-bold">
                  {t(`platform.overview.group.${group.id}`)}
                </h2>
                <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
                  {group.items.map(({ key, to, urgent }) => (
                    <Link key={key} to={to} className="rounded-2xl">
                      <StatCard
                        className="h-full transition-colors hover:bg-muted"
                        label={t(`platform.overview.${key}`)}
                        value={formatNumber(data[key])}
                        {...(urgent && data[key] > 0 ? { hint: t('platform.overview.needsYou') } : {})}
                      />
                    </Link>
                  ))}
                </div>
              </section>
            ))}
          </div>
        )}
      </QueryState>
    </div>
  );
}
