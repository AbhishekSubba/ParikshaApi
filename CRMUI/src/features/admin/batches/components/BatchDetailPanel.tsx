import { forwardRef } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { UserPlus } from 'lucide-react';
import { paths } from '@/app/paths';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { formatDate, formatINR, formatNumber, formatPercent } from '@/lib/format';
import type { BatchDetail } from '@/types';

export interface BatchDetailPanelProps {
  batch: BatchDetail;
  /** Only the institute admin can add students or open the full student list. Teachers see the batch. */
  canManage: boolean;
  onAddStudents: () => void;
}

/** The chosen batch: its numbers, the series it gets, and the students who joined last. */
export const BatchDetailPanel = forwardRef<HTMLHeadingElement, BatchDetailPanelProps>(function BatchDetailPanel({ batch, canManage, onAddStudents }, headingRef) {
  const { t } = useTranslation();

  const facts: { label: string; value: string }[] = [
    { label: t('admin.batches.fact.students'), value: t('admin.batches.seatsOf', { filled: formatNumber(batch.seatsFilled), seats: formatNumber(batch.seats) }) },
    { label: t('admin.batches.fact.attendance'), value: formatPercent(batch.avgAttendance) },
    { label: t('admin.batches.fact.percentile'), value: batch.avgPercentile.toFixed(1) },
    { label: t('admin.batches.fact.fee'), value: formatINR(batch.feePerStudent) },
  ];

  return (
    <Card role="region" className="space-y-5 p-4 sm:p-5" aria-labelledby="batch-title">
      <div className="space-y-1">
        <h2 id="batch-title" ref={headingRef} tabIndex={-1} className="text-xl font-bold outline-none">
          {batch.name}
        </h2>
        <p className="text-sm text-muted-foreground">{t('admin.batches.scheduleLine', { schedule: batch.schedule, date: formatDate(batch.startsOn) })}</p>
        <p className="text-sm text-muted-foreground">{t('admin.batches.teacher', { name: batch.teacherName })}</p>
      </div>

      <dl className="grid gap-3 sm:grid-cols-2">
        {facts.map((fact) => (
          <div key={fact.label} className="rounded-xl bg-muted p-3">
            <dt className="text-xs text-muted-foreground">{fact.label}</dt>
            <dd className="tabular text-lg font-bold">{fact.value}</dd>
          </div>
        ))}
      </dl>

      <section aria-labelledby="batch-series" className="space-y-2">
        <h3 id="batch-series" className="text-sm font-bold">
          {t('admin.batches.seriesIncluded')}
        </h3>
        {batch.series.length === 0 ? (
          <p className="text-sm text-muted-foreground">{t('admin.batches.noSeries')}</p>
        ) : (
          <ul className="space-y-1.5">
            {batch.series.map((item) => (
              <li key={item.id} className="rounded-xl border px-3 py-2 text-sm font-medium">
                {item.name}
              </li>
            ))}
          </ul>
        )}
      </section>

      <section aria-labelledby="batch-people" className="space-y-2">
        <h3 id="batch-people" className="text-sm font-bold">
          {t('admin.batches.recentStudents')}
        </h3>
        {batch.recentStudents.length === 0 ? (
          <p className="text-sm text-muted-foreground">{t('admin.batches.noStudents')}</p>
        ) : (
          <ul className="divide-y rounded-xl border">
            {batch.recentStudents.map((student) => (
              <li key={student.id} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2 text-sm">
                <span className="font-medium">{student.name}</span>
                <span className="text-muted-foreground">{t('admin.batches.joined', { date: formatDate(student.joinedOn) })}</span>
              </li>
            ))}
          </ul>
        )}
      </section>

      {canManage ? (
        <>
          <div className="flex flex-wrap gap-2">
            <Button onClick={onAddStudents} disabled={batch.seatsFilled >= batch.seats}>
              <UserPlus aria-hidden="true" />
              {t('admin.batches.addStudents.button')}
            </Button>
            <Button asChild variant="secondary">
              <Link to={`${paths.admin.students}?batch=${batch.id}`}>{t('admin.batches.viewAll')}</Link>
            </Button>
          </div>
          {batch.seatsFilled >= batch.seats ? <p className="text-sm text-muted-foreground">{t('admin.batches.full')}</p> : null}
        </>
      ) : null}
    </Card>
  );
});
