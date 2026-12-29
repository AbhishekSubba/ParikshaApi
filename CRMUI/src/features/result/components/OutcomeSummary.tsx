import { Clock } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Badge } from '@/components/ui/badge';
import { Card } from '@/components/ui/card';
import { formatDuration } from '@/lib/format';
import type { ResultReport } from '@/types';
import { outcomeLook, outcomeOrder } from '../lib/outcome';
import { durationLabel } from '@/features/student/lib/labels';

/** How the questions went, and how much of the time was used. Shown under the five numbers. */
export function OutcomeSummary({ report }: { report: ResultReport }) {
  const { t } = useTranslation();
  const counts = { correct: report.correct, partial: report.partial, wrong: report.wrong, skipped: report.skipped };

  return (
    <Card className="flex flex-wrap items-center justify-between gap-x-6 gap-y-3 p-4">
      <ul aria-label={t('result.summary.label')} className="flex flex-wrap gap-2">
        {outcomeOrder
          .filter((outcome) => outcome !== 'partial' || counts.partial > 0)
          .map((outcome) => {
            const look = outcomeLook[outcome];
            return (
              <li key={outcome}>
                <Badge tone={look.tone} className="tabular px-3 py-1 text-sm">
                  <look.icon className="size-4" aria-hidden="true" />
                  {t('result.summary.count', { count: counts[outcome], label: t(`result.outcome.${outcome}`) })}
                </Badge>
              </li>
            );
          })}
      </ul>
      <p className="tabular flex items-center gap-1.5 text-sm text-muted-foreground">
        <Clock className="size-4" aria-hidden="true" />
        {t('result.summary.time', { taken: formatDuration(report.timeTakenSeconds), total: durationLabel(t, report.durationMinutes) })}
      </p>
    </Card>
  );
}
