import { ArrowDown, ArrowUp } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Badge } from '@/components/ui/badge';
import { Card } from '@/components/ui/card';
import { formatDuration } from '@/lib/format';
import type { ResultSection } from '@/types';

export interface SectionScoresProps {
  sections: ResultSection[];
}

function share(value: number, max: number): number {
  if (max <= 0) return 0;
  return Math.min(100, Math.max(0, (value / max) * 100));
}

function round(value: number): number {
  return Math.round(value * 100) / 100;
}

function SectionRow({ section }: { section: ResultSection }) {
  const { t } = useTranslation();
  const difference = round(section.score - section.batchAverage);
  const above = difference >= 0;

  return (
    <li className="space-y-2 py-3 first:pt-0 last:pb-0">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 className="text-base font-bold">{section.name}</h3>
        <Badge tone={above ? 'success' : 'warning'} className="tabular">
          {above ? <ArrowUp className="size-3" aria-hidden="true" /> : <ArrowDown className="size-3" aria-hidden="true" />}
          {t(above ? 'result.sections.above' : 'result.sections.below', { count: Math.abs(difference) })}
        </Badge>
      </div>

      {/* The bars only picture the two numbers written beside them, so they are hidden from screen readers. */}
      <dl className="space-y-1.5">
        <div className="flex items-center gap-3">
          <dt className="w-20 shrink-0 text-sm font-semibold sm:w-28">{t('result.sections.you')}</dt>
          <dd className="flex min-w-0 flex-1 items-center gap-3">
            <span aria-hidden="true" className="h-3 flex-1 overflow-hidden rounded-full bg-muted">
              <span className="block h-full rounded-full bg-primary" style={{ width: `${share(section.score, section.maxScore)}%` }} />
            </span>
            <span className="tabular w-20 shrink-0 text-right text-sm font-bold">
              {round(section.score)} / {section.maxScore}
            </span>
          </dd>
        </div>
        <div className="flex items-center gap-3">
          <dt className="w-20 shrink-0 text-sm text-muted-foreground sm:w-28">{t('result.sections.average')}</dt>
          <dd className="flex min-w-0 flex-1 items-center gap-3">
            <span aria-hidden="true" className="h-3 flex-1 overflow-hidden rounded-full bg-muted">
              <span className="block h-full rounded-full bg-muted-foreground/60" style={{ width: `${share(section.batchAverage, section.maxScore)}%` }} />
            </span>
            <span className="tabular w-20 shrink-0 text-right text-sm text-muted-foreground">{round(section.batchAverage)}</span>
          </dd>
        </div>
      </dl>

      <p className="tabular text-xs text-muted-foreground">
        {t('result.sections.counts', {
          correct: section.correct,
          wrong: section.wrong,
          skipped: section.skipped,
          time: formatDuration(section.timeSeconds),
        })}
        {section.partial > 0 ? ` · ${t('result.sections.partial', { count: section.partial })}` : ''}
      </p>
    </li>
  );
}

export function SectionScores({ sections }: SectionScoresProps) {
  const { t } = useTranslation();

  if (sections.length === 0) {
    return (
      <Card className="p-5">
        <p className="text-center text-sm text-muted-foreground">{t('result.sections.empty')}</p>
      </Card>
    );
  }

  return (
    <Card className="p-4 sm:p-5">
      <ul className="divide-y">
        {sections.map((section) => (
          <SectionRow key={section.id} section={section} />
        ))}
      </ul>
    </Card>
  );
}
