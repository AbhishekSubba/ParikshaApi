import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { paths } from '@/app/paths';
import { Card } from '@/components/ui/card';
import { Progress } from '@/components/ui/progress';
import { formatMinSec, formatPercent } from '@/lib/format';
import type { HardQuestion } from '@/types';

export interface HardestQuestionsProps {
  questions: HardQuestion[];
}

/** The questions fewest students got right, so a teacher can check the key or teach the topic again. */
export function HardestQuestions({ questions }: HardestQuestionsProps) {
  const { t } = useTranslation();

  return (
    <Card role="region" aria-labelledby="hardest-title" className="overflow-hidden">
      <h2 id="hardest-title" className="p-4 text-base font-bold sm:px-5">
        {t('admin.analytics.hardest.title')}
      </h2>

      {questions.length === 0 ? (
        <p className="border-t px-4 py-8 text-center text-sm text-muted-foreground">{t('admin.analytics.hardest.empty')}</p>
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full min-w-[640px] text-sm">
            <caption className="sr-only">{t('admin.analytics.hardest.caption')}</caption>
            <thead>
              <tr className="border-y bg-muted text-left text-xs text-muted-foreground">
                <th scope="col" className="px-4 py-2 font-semibold sm:pl-5">
                  {t('admin.analytics.hardest.colQuestion')}
                </th>
                <th scope="col" className="px-3 py-2 font-semibold">
                  {t('admin.analytics.hardest.colTopic')}
                </th>
                <th scope="col" className="px-3 py-2 font-semibold">
                  {t('admin.analytics.hardest.colCorrect')}
                </th>
                <th scope="col" className="px-3 py-2 text-right font-semibold">
                  {t('admin.analytics.hardest.colTime')}
                </th>
                <th scope="col" className="px-3 py-2 sm:pr-5">
                  <span className="sr-only">{t('admin.analytics.hardest.colOpen')}</span>
                </th>
              </tr>
            </thead>
            <tbody className="divide-y">
              {questions.map((question) => (
                <tr key={question.questionId}>
                  <th scope="row" className="px-4 py-3 text-left font-semibold sm:pl-5">
                    {t('admin.analytics.hardest.question', { number: question.number, stem: question.stemShort })}
                  </th>
                  <td className="whitespace-nowrap px-3 py-3 text-muted-foreground">{t('admin.analytics.hardest.topic', { subject: question.subject, topic: question.topic })}</td>
                  <td className="px-3 py-3">
                    <div className="flex items-center gap-2">
                      <Progress value={question.correctPercent} label={t('admin.analytics.hardest.bar', { number: question.number })} className="w-24" barClassName="bg-warning" />
                      <span className="tabular w-10 font-semibold">{formatPercent(question.correctPercent)}</span>
                    </div>
                  </td>
                  <td className="tabular whitespace-nowrap px-3 py-3 text-right">{formatMinSec(question.averageTimeSeconds)}</td>
                  <td className="px-3 py-3 text-right sm:pr-5">
                    <Link
                      to={paths.admin.questionEdit(question.questionId)}
                      aria-label={t('admin.analytics.hardest.openLabel', { number: question.number })}
                      className="font-semibold text-primary-text hover:underline"
                    >
                      {t('admin.analytics.hardest.open')}
                    </Link>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </Card>
  );
}
