import { useTranslation } from 'react-i18next';
import { Card } from '@/components/ui/card';
import { marksForQuestions } from '@/lib/testRules';
import type { ExamId, ReviewStatus, TestStatus, TimingMode } from '@/types';
import { TestStatusBadge } from '../../components/StatusBadge';
import { durationParts } from '../lib/draft';

export interface SummaryCardProps {
  exam: ExamId;
  added: number;
  needed: number;
  durationMinutes: number;
  timingMode: TimingMode;
  status: TestStatus;
  review: ReviewStatus;
}

export function SummaryCard({ exam, added, needed, durationMinutes, timingMode, status, review }: SummaryCardProps) {
  const { t } = useTranslation();
  const { hours, minutes } = durationParts(durationMinutes);
  const durationText = hours === 0 ? t('admin.tests.minutes', { count: minutes }) : minutes === 0 ? t('admin.tests.hours', { count: hours }) : `${t('admin.tests.hours', { count: hours })} ${t('admin.tests.minutes', { count: minutes })}`;

  const rows: { label: string; value: string }[] = [
    { label: t('admin.tests.summary.questions'), value: t('admin.tests.addedOf', { added, total: needed }) },
    { label: t('admin.tests.summary.marks'), value: String(marksForQuestions(exam, needed)) },
    { label: t('admin.tests.summary.duration'), value: durationText },
    { label: t('admin.tests.summary.timer'), value: t(`admin.tests.summary.timerMode.${timingMode}`) },
  ];

  return (
    <Card className="space-y-3 p-4 sm:p-5">
      <h2 className="text-base font-bold">{t('admin.tests.summary.title')}</h2>
      <dl className="space-y-2 text-sm">
        {rows.map((row) => (
          <div key={row.label} className="flex items-baseline justify-between gap-3">
            <dt className="text-muted-foreground">{row.label}</dt>
            <dd className="tabular font-semibold">{row.value}</dd>
          </div>
        ))}
        <div className="flex items-center justify-between gap-3">
          <dt className="text-muted-foreground">{t('admin.tests.summary.status')}</dt>
          <dd>
            <TestStatusBadge status={status} review={review} />
          </dd>
        </div>
      </dl>
    </Card>
  );
}
