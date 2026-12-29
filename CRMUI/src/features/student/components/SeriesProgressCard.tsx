import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Button } from '@/components/ui/button';
import { Progress } from '@/components/ui/progress';
import { cn } from '@/lib/cn';
import type { EnrolledSeries } from '@/types';
import { seriesNextNote } from '../lib/labels';

export interface SeriesProgressCardProps {
  series: EnrolledSeries;
  /** Where the "Open" button goes. Leave out for a plain card. */
  openTo?: string;
  className?: string;
}

export function SeriesProgressCard({ series, openTo, className }: SeriesProgressCardProps) {
  const { t } = useTranslation();
  const percent = series.totalTests === 0 ? 0 : (series.completedTests / series.totalTests) * 100;

  return (
    <div className={cn('space-y-2 rounded-xl border bg-card p-3.5', className)}>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="font-semibold">{series.name}</p>
        <p className="tabular text-sm text-muted-foreground">
          {t('student.dashboard.seriesProgress', { done: series.completedTests, total: series.totalTests })}
        </p>
      </div>
      <Progress value={percent} label={t('student.dashboard.progressLabel', { name: series.name })} />
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-[13px] text-muted-foreground">{seriesNextNote(t, series)}</p>
        {openTo ? (
          <Button asChild variant="secondary" size="sm">
            <Link to={openTo}>
              {t('student.tests.open')}
              <span className="sr-only">: {series.name}</span>
            </Link>
          </Button>
        ) : null}
      </div>
    </div>
  );
}
