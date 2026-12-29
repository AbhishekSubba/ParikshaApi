import { Clock, FileQuestion, Trophy } from 'lucide-react';
import type { LucideIcon } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { PaletteLegend } from '@/components/exam/QuestionPalette';
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card';
import { durationLabel } from '@/features/student/lib/labels';
import type { InstructionsData } from '../lib/instructionsData';
import { markingText } from './QuestionMeta';

function Fact({ Icon, label, value }: { Icon: LucideIcon; label: string; value: string }) {
  return (
    // The label comes first in the page order, so a screen reader says "Time, 3 hours". Sighted readers see the number first.
    <li className="flex flex-1 flex-col items-center gap-1 px-2 py-3 text-center">
      <Icon className="order-1 size-5 text-primary-text" aria-hidden="true" />
      <span className="order-3 text-xs text-muted-foreground">{label}</span>
      <span className="tabular order-2 text-base font-bold leading-5">{value}</span>
    </li>
  );
}

/**
 * The rules of the test in plain words: time, sections, marking, what the colours mean and what is not allowed.
 * Shown before the test starts and again, in a dialog, while the student is taking it.
 */
export function InstructionsBody({ data }: { data: InstructionsData }) {
  const { t } = useTranslation();

  return (
    <div className="space-y-3">
      <Card>
        <ul className="flex divide-x">
          <Fact Icon={Clock} label={t('exam.instructions.facts.duration')} value={durationLabel(t, data.durationMinutes)} />
          <Fact Icon={FileQuestion} label={t('exam.instructions.facts.questions')} value={String(data.totalQuestions)} />
          <Fact Icon={Trophy} label={t('exam.instructions.facts.marks')} value={String(data.totalMarks)} />
        </ul>
      </Card>

      {data.sections.length > 1 ? (
        <Card>
          <CardHeader className="pb-2 sm:pb-2">
            <CardTitle>{t('exam.instructions.sections.title')}</CardTitle>
          </CardHeader>
          <CardContent>
            <ul className="divide-y text-sm">
              {data.sections.map((section) => (
                <li key={section.id} className="flex justify-between gap-3 py-2">
                  <span className="font-medium">{section.name}</span>
                  <span className="tabular text-muted-foreground">{t('exam.instructions.sections.count', { count: section.questionCount })}</span>
                </li>
              ))}
            </ul>
            <p className="mt-2 text-[13px] leading-[18px] text-muted-foreground">{t('exam.instructions.sections.timing')}</p>
          </CardContent>
        </Card>
      ) : null}

      <Card>
        <CardHeader className="pb-2 sm:pb-2">
          <CardTitle>{t('exam.instructions.marking.title')}</CardTitle>
        </CardHeader>
        <CardContent>
          <ul className="divide-y text-sm">
            {data.marking.map((line) => (
              <li key={line.type} className="flex flex-col gap-0.5 py-2 sm:flex-row sm:justify-between sm:gap-3">
                <span className="font-medium">{t(`exam.questionType.${line.type}`)}</span>
                <span className="tabular text-muted-foreground">{markingText(t, line.type, line)}</span>
              </li>
            ))}
          </ul>
          <p className="mt-2 text-[13px] leading-[18px] text-muted-foreground">{t('exam.instructions.marking.skipped')}</p>
        </CardContent>
      </Card>

      <Card>
        <CardHeader className="pb-2 sm:pb-2">
          <CardTitle>{t('exam.instructions.palette')}</CardTitle>
        </CardHeader>
        <CardContent>
          <PaletteLegend />
        </CardContent>
      </Card>

      <Card>
        <CardHeader className="pb-2 sm:pb-2">
          <CardTitle>{t('exam.instructions.rules.title')}</CardTitle>
        </CardHeader>
        <CardContent>
          <ul className="list-disc space-y-1.5 pl-5 text-sm leading-5">
            {data.warnOnTabSwitch ? <li>{t('exam.instructions.rules.stay')}</li> : null}
            {data.warnOnTabSwitch && data.tabSwitchLimit > 0 ? <li>{t('exam.instructions.rules.limit', { limit: data.tabSwitchLimit })}</li> : null}
            <li>{t('exam.instructions.rules.autosave')}</li>
            <li>{t('exam.instructions.rules.timer')}</li>
            <li>{t('exam.instructions.rules.once')}</li>
          </ul>
        </CardContent>
      </Card>
    </div>
  );
}
