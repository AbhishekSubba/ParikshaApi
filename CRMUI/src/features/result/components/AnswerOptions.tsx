import { Check, X } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { RichText } from '@/components/exam/RichText';
import { Badge } from '@/components/ui/badge';
import { cn } from '@/lib/cn';
import type { ReviewQuestion } from '@/types';

/**
 * The choices of a reviewed question, with the right ones and the student's own marked in words and symbols.
 * Colour backs the words up but never carries the meaning alone.
 */
export function AnswerOptions({ question }: { question: ReviewQuestion }) {
  const { t } = useTranslation();

  return (
    <ul className="space-y-2">
      {question.options.map((option) => {
        const isCorrect = question.correctKeys.includes(option.key);
        const isYours = question.yourKeys.includes(option.key);
        return (
          <li
            key={option.key}
            className={cn(
              'flex items-start gap-3 rounded-xl border-2 px-3 py-2.5',
              isCorrect && 'border-success bg-success-soft',
              !isCorrect && isYours && 'border-destructive bg-destructive-soft',
              !isCorrect && !isYours && 'border-input bg-card',
            )}
          >
            <span aria-hidden="true" className="mt-0.5 flex size-[26px] shrink-0 items-center justify-center rounded-md bg-muted text-xs font-semibold text-foreground">
              {option.key}
            </span>
            <span className="sr-only">{option.key}. </span>
            <div className="min-w-0 flex-1 space-y-1.5">
              <RichText as="span" value={option.text} className="block text-[15px] leading-[21px]" />
              {isCorrect || isYours ? (
                <div className="flex flex-wrap gap-1.5">
                  {isCorrect ? (
                    <Badge tone="success">
                      <Check className="size-3" aria-hidden="true" />
                      {t('result.review.correctAnswer')}
                    </Badge>
                  ) : null}
                  {isYours ? (
                    <Badge tone={isCorrect ? 'success' : 'destructive'}>
                      {isCorrect ? <Check className="size-3" aria-hidden="true" /> : <X className="size-3" aria-hidden="true" />}
                      {t('result.review.yourAnswer')}
                    </Badge>
                  ) : null}
                </div>
              ) : null}
            </div>
          </li>
        );
      })}
    </ul>
  );
}

/** The two numbers of a numerical question side by side. */
export function NumericComparison({ question }: { question: ReviewQuestion }) {
  const { t } = useTranslation();
  const answered = question.yourNumeric.trim().length > 0;
  const right = question.numericAnswer;
  const correct = question.outcome === 'correct';

  return (
    <dl className="grid gap-2 sm:grid-cols-2">
      <div className={cn('rounded-xl border-2 px-3 py-2.5', !answered && 'border-input bg-card', answered && correct && 'border-success bg-success-soft', answered && !correct && 'border-destructive bg-destructive-soft')}>
        <dt className="text-xs font-semibold text-muted-foreground">{t('result.review.yourAnswer')}</dt>
        <dd className="tabular mt-0.5 flex flex-wrap items-center gap-2 text-lg font-bold">
          {answered ? question.yourNumeric : <span className="text-sm font-semibold text-muted-foreground">{t('result.review.notAnswered')}</span>}
          {answered ? (
            <Badge tone={correct ? 'success' : 'destructive'}>
              {correct ? <Check className="size-3" aria-hidden="true" /> : <X className="size-3" aria-hidden="true" />}
              {t(correct ? 'result.outcome.correct' : 'result.outcome.wrong')}
            </Badge>
          ) : null}
        </dd>
      </div>
      <div className="rounded-xl border-2 border-success bg-success-soft px-3 py-2.5">
        <dt className="text-xs font-semibold text-success-text">{t('result.review.correctAnswer')}</dt>
        <dd className="tabular mt-0.5 text-lg font-bold">
          {right ? String(right.value) : '—'}
          {right && right.tolerance > 0 ? <span className="ml-2 text-sm font-semibold text-muted-foreground">{t('result.review.tolerance', { value: right.tolerance })}</span> : null}
        </dd>
      </div>
    </dl>
  );
}
