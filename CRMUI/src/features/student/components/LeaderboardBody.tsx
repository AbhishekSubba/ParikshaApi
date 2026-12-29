import { useTranslation } from 'react-i18next';
import { Card } from '@/components/ui/card';
import { DataTable, type DataColumn } from '@/components/common/DataTable';
import { cn } from '@/lib/cn';
import { formatNumber, formatPercentile } from '@/lib/format';
import type { LeaderboardEntry, LeaderboardView } from '@/types';

export function LeaderboardBody({ view, scopeLabel }: { view: LeaderboardView; scopeLabel: string }) {
  const { t } = useTranslation();

  const nameOf = (row: LeaderboardEntry): string => (row.isYou ? t('student.leaderboard.you', { name: row.displayName }) : row.displayName);

  const columns: DataColumn<LeaderboardEntry>[] = [
    {
      id: 'rank',
      header: t('student.leaderboard.colRank'),
      cell: (row) => <span className="tabular font-bold">{formatNumber(row.rank)}</span>,
    },
    {
      id: 'student',
      header: t('student.leaderboard.colStudent'),
      cell: (row) => (
        <div>
          <p className={cn(row.isYou && 'font-bold')}>{nameOf(row)}</p>
          {row.city ? <p className="text-xs text-muted-foreground">{row.city}</p> : null}
        </div>
      ),
    },
    {
      id: 'score',
      header: t('student.leaderboard.colScore'),
      align: 'right',
      cell: (row) => <span className="tabular font-bold">{row.score}</span>,
    },
  ];

  return (
    <div className="space-y-4">
      <div className="grid gap-3 sm:grid-cols-2">
        <Card className="p-4">
          <p className="text-xs font-bold uppercase tracking-wide text-muted-foreground">{t('student.leaderboard.yourRank')}</p>
          <p className="tabular mt-1 text-4xl font-bold leading-10">{formatNumber(view.you.rank)}</p>
          <p className="mt-1 text-sm text-muted-foreground">{t('student.leaderboard.ofStudents', { count: view.totalStudents, formattedCount: formatNumber(view.totalStudents) })}</p>
        </Card>
        <Card className="p-4">
          <p className="text-xs font-bold uppercase tracking-wide text-muted-foreground">{t('student.leaderboard.score')}</p>
          <p className="tabular mt-1 text-4xl font-bold leading-10">
            {view.you.score}
            <span className="text-base font-normal text-muted-foreground"> {t('student.leaderboard.scoreOf', { max: view.you.maxScore })}</span>
          </p>
          <p className="mt-1 text-sm text-muted-foreground">{t('student.leaderboard.percentile', { value: formatPercentile(view.you.percentile) })}</p>
        </Card>
      </div>

      <section aria-labelledby="top-five" className="space-y-2">
        <h2 id="top-five" className="text-base font-bold">
          {t('student.leaderboard.topTitle', { test: view.testName, scope: scopeLabel })}
        </h2>
        <DataTable<LeaderboardEntry>
          caption={t('student.leaderboard.tableCaption')}
          columns={columns}
          rows={view.top}
          getRowId={(row) => String(row.rank)}
          pagination={false}
          minWidth={320}
          rowClassName={(row) => (row.isYou ? 'bg-primary-soft' : undefined)}
        />
        <p className="text-xs text-muted-foreground">{t('student.leaderboard.optInNote')}</p>
      </section>

      <section aria-labelledby="near-you" className="space-y-2">
        <h2 id="near-you" className="text-base font-bold">
          {t('student.leaderboard.nearTitle')}
        </h2>
        <Card className="overflow-hidden">
          <ul className="divide-y">
            {view.near.map((row) => (
              <li key={row.rank} className={cn('flex items-center gap-4 px-4 py-3', row.isYou && 'bg-primary-soft font-bold')}>
                <span className="tabular w-16 text-sm">{formatNumber(row.rank)}</span>
                <span className="flex-1">{nameOf(row)}</span>
                <span className="tabular">{row.score}</span>
              </li>
            ))}
          </ul>
        </Card>
      </section>
    </div>
  );
}
