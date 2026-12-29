import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { CalendarClock } from 'lucide-react';
import { paths } from '@/app/paths';
import { Button } from '@/components/ui/button';
import { useCountdown } from '@/hooks/useCountdown';
import { formatCountdown, formatDateTime } from '@/lib/format';
import type { StudentTest } from '@/types';
import { durationLabel } from '../lib/labels';

export function NextTestCard({ test }: { test: StudentTest }) {
  const { t } = useTranslation();
  const remaining = useCountdown(test.opensAt);
  const isOpen = test.status === 'live' || remaining === 0;

  return (
    <section aria-labelledby="next-test" className="rounded-2xl border-2 border-primary bg-primary-soft p-4 text-foreground sm:p-5">
      <p className="flex items-center gap-1.5 text-xs font-bold uppercase tracking-wide text-primary-text">
        <CalendarClock className="size-4" aria-hidden="true" />
        {t('student.dashboard.nextLive')}
      </p>
      <h2 id="next-test" className="mt-1.5 text-lg font-bold leading-6">
        {test.seriesLabel} · {test.name}
      </h2>
      <p className="mt-1 text-sm text-muted-foreground">
        {t('student.dashboard.details', {
          when: formatDateTime(test.opensAt),
          duration: durationLabel(t, test.durationMinutes),
          marks: test.totalMarks,
        })}
      </p>
      <div className="mt-4 flex flex-wrap items-center justify-between gap-3">
        <p className="tabular text-2xl font-bold">
          {isOpen ? t('student.dashboard.openNow') : t('student.dashboard.startsIn', { time: formatCountdown(remaining) })}
        </p>
        <Button asChild>
          <Link to={paths.student.instructions(test.id)}>{t('student.dashboard.readInstructions')}</Link>
        </Button>
      </div>
    </section>
  );
}
