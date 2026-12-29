import type { TFunction } from 'i18next';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { AlertTriangle, CalendarPlus } from 'lucide-react';
import { paths } from '@/app/paths';
import { EmptyState } from '@/components/common/EmptyState';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { formatDateTime, formatNumber, formatTime } from '@/lib/format';
import type { AdminTestRow } from '@/types';
import { TestStatusBadge } from '../../components/StatusBadge';

export interface UpcomingTestsProps {
  tests: AdminTestRow[];
}

/** "Live now, ends 1:30 pm" for a test in progress, and the start for one that has not begun. */
function whenText(row: AdminTestRow, t: TFunction): string {
  if (!row.opensAt) return t('admin.tests.noDate');
  if (row.status === 'live') {
    const ends = new Date(new Date(row.opensAt).getTime() + row.durationMinutes * 60_000);
    return t('admin.dashboard.upcoming.liveEnds', { time: formatTime(ends) });
  }
  return formatDateTime(row.opensAt);
}

export function UpcomingTests({ tests }: UpcomingTestsProps) {
  const { t } = useTranslation();

  return (
    <Card role="region" aria-labelledby="upcoming-title" className="overflow-hidden">
      <div className="flex items-center justify-between gap-3 p-4 sm:px-5">
        <h2 id="upcoming-title" className="text-base font-bold">
          {t('admin.dashboard.upcoming.title')}
        </h2>
        <Link to={paths.admin.tests} className="text-sm font-semibold text-primary-text hover:underline">
          {t('admin.dashboard.upcoming.all')}
        </Link>
      </div>

      {tests.length === 0 ? (
        <EmptyState
          icon={<CalendarPlus />}
          title={t('admin.dashboard.upcoming.emptyTitle')}
          description={t('admin.dashboard.upcoming.emptyText')}
          action={
            <Button asChild>
              <Link to={paths.admin.testNew}>{t('admin.tests.create')}</Link>
            </Button>
          }
        />
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full min-w-[600px] text-sm">
            <caption className="sr-only">{t('admin.dashboard.upcoming.caption')}</caption>
            <thead>
              <tr className="border-y bg-muted text-left text-xs text-muted-foreground">
                <th scope="col" className="px-4 py-2 font-semibold sm:pl-5">
                  {t('admin.dashboard.upcoming.colTest')}
                </th>
                <th scope="col" className="px-3 py-2 font-semibold">
                  {t('admin.dashboard.upcoming.colWhen')}
                </th>
                <th scope="col" className="px-3 py-2 text-right font-semibold">
                  {t('admin.dashboard.upcoming.colRegistered')}
                </th>
                <th scope="col" className="px-3 py-2 text-right font-semibold">
                  {t('admin.dashboard.upcoming.colQuestions')}
                </th>
                <th scope="col" className="px-3 py-2 font-semibold sm:pr-5">
                  {t('admin.dashboard.upcoming.colStatus')}
                </th>
              </tr>
            </thead>
            <tbody className="divide-y">
              {tests.map((row) => {
                const short = row.addedQuestions < row.totalQuestions;
                return (
                  <tr key={row.id}>
                    <th scope="row" className="px-4 py-3 text-left font-semibold sm:pl-5">
                      <Link to={paths.admin.testBuilder(row.id)} className="hover:text-primary-text hover:underline">
                        {row.name}
                      </Link>
                    </th>
                    <td className="whitespace-nowrap px-3 py-3">{whenText(row, t)}</td>
                    <td className="tabular px-3 py-3 text-right">{formatNumber(row.registered)}</td>
                    <td className="tabular whitespace-nowrap px-3 py-3 text-right">
                      <span className={short ? 'inline-flex items-center gap-1 font-semibold text-warning-text' : undefined}>
                        {short ? <AlertTriangle className="size-3.5" aria-hidden="true" /> : null}
                        {short ? t('admin.tests.addedOf', { added: row.addedQuestions, total: row.totalQuestions }) : row.totalQuestions}
                        {short ? <span className="sr-only">{t('admin.tests.incomplete')}</span> : null}
                      </span>
                    </td>
                    <td className="px-3 py-3 sm:pr-5">
                      <TestStatusBadge status={row.status} />
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </Card>
  );
}
