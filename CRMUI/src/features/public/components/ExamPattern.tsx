import { useTranslation } from 'react-i18next';
import { Card, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { getExamPreset } from '@/config/exams';
import { formatMarks } from '@/lib/format';
import type { ExamId, MarkingScheme, QuestionType } from '@/types';

function Fact({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-xl bg-muted p-3">
      <dt className="text-xs text-muted-foreground">{label}</dt>
      <dd className="tabular mt-0.5 font-bold">{value}</dd>
    </div>
  );
}

export function ExamPattern({ exam }: { exam: ExamId }) {
  const { t } = useTranslation();
  const preset = getExamPreset(exam);
  const sectional = preset.timingMode === 'sectional';
  const marking = Object.entries(preset.marking) as [QuestionType, MarkingScheme][];

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t('public.seriesDetail.patternTitle')}</CardTitle>
        <CardDescription>{t('public.seriesDetail.patternHint')}</CardDescription>
      </CardHeader>

      <dl className="grid grid-cols-2 gap-2.5 px-4 pb-4 sm:grid-cols-4 sm:px-5">
        <Fact label={t('public.seriesDetail.patternDuration')} value={t('public.seriesDetail.minutes', { count: preset.durationMinutes })} />
        <Fact label={t('public.seriesDetail.patternQuestions')} value={String(preset.totalQuestions)} />
        <Fact label={t('public.seriesDetail.patternMarks')} value={String(preset.totalMarks)} />
        <Fact label={t('public.seriesDetail.patternClock')} value={t(`public.seriesDetail.timing.${preset.timingMode}`)} />
      </dl>

      <div className="overflow-x-auto border-t">
        <table className="w-full min-w-[20rem] text-sm">
          <caption className="sr-only">{t('public.seriesDetail.sectionsHeading')}</caption>
          <thead>
            <tr className="bg-muted text-left text-xs font-semibold text-muted-foreground">
              <th scope="col" className="px-4 py-2.5 sm:px-5">
                {t('public.seriesDetail.colSection')}
              </th>
              <th scope="col" className="px-3 py-2.5 text-right">
                {t('public.seriesDetail.colQuestions')}
              </th>
              {sectional ? (
                <th scope="col" className="px-4 py-2.5 text-right sm:px-5">
                  {t('public.seriesDetail.colTime')}
                </th>
              ) : null}
            </tr>
          </thead>
          <tbody>
            {preset.sections.map((section) => (
              <tr key={section.id} className="border-t">
                <th scope="row" className="px-4 py-2.5 text-left font-medium sm:px-5">
                  {section.name}
                </th>
                <td className="tabular px-3 py-2.5 text-right">{section.questionCount}</td>
                {sectional ? (
                  <td className="tabular px-4 py-2.5 text-right sm:px-5">
                    {section.durationMinutes ? t('public.seriesDetail.minutes', { count: section.durationMinutes }) : ''}
                  </td>
                ) : null}
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className="space-y-2 border-t px-4 py-4 sm:px-5">
        <h3 className="text-sm font-bold">{t('public.seriesDetail.markingHeading')}</h3>
        <ul className="space-y-1 text-sm text-muted-foreground">
          {marking.map(([type, scheme]) => (
            <li key={type}>
              {scheme.wrong === 0
                ? t('public.seriesDetail.markingNoNegative', { type: t(`exam.questionType.${type}`), correct: formatMarks(scheme.correct) })
                : t('public.seriesDetail.markingRow', {
                    type: t(`exam.questionType.${type}`),
                    correct: formatMarks(scheme.correct),
                    wrong: formatMarks(scheme.wrong),
                  })}
            </li>
          ))}
        </ul>
      </div>
    </Card>
  );
}
