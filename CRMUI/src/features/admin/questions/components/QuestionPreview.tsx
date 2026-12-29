import { useTranslation } from 'react-i18next';
import { RichText } from '@/components/exam/RichText';
import { cn } from '@/lib/cn';
import { schemeText } from '@/lib/testRules';
import type { QuestionInput } from '@/types';
import { textOf } from '@/lib/questionRules';

/**
 * How the question looks to a student on a phone. It is a picture of the attempt screen, so it cannot be answered.
 * The right answer is marked, because this is the teacher's view.
 */
export function QuestionPreview({ question }: { question: QuestionInput }) {
  const { t } = useTranslation();
  const multiple = question.type === 'multiple';
  const hasStem = textOf(question.stem).length > 0;

  return (
    <section aria-labelledby="preview-title" className="space-y-2">
      <div className="flex items-center justify-between gap-2">
        <h2 id="preview-title" className="text-base font-bold">
          {t('admin.editor.previewTitle')}
        </h2>
        <span className="text-xs text-muted-foreground">{t('admin.editor.previewPhone')}</span>
      </div>

      <div className="mx-auto w-full max-w-[320px] rounded-[28px] border-[6px] border-foreground/80 bg-background p-3 shadow-sm">
        <p className="mb-2 text-[11px] font-semibold text-muted-foreground">
          {t(`exam.questionType.${question.type}`)} · {schemeText(question.marking)}
        </p>

        {question.type === 'passage' && question.passage ? (
          <div className="mb-2 rounded-lg border bg-card p-2 text-[13px] leading-5">
            {question.passage.title ? <p className="mb-1 font-semibold">{question.passage.title}</p> : null}
            <RichText value={question.passage.body} />
          </div>
        ) : null}

        <div className="text-[14px] leading-[21px]">
          {hasStem ? <RichText value={question.stem} /> : <p className="italic text-muted-foreground">{t('admin.editor.previewNoQuestion')}</p>}
        </div>

        {question.figure ? (
          <figure className="mt-2">
            <img src={question.figure.src} alt={question.figure.alt} className="max-h-28 w-auto rounded-lg border bg-white" />
            {question.figure.caption ? <figcaption className="mt-1 text-[11px] text-muted-foreground">{question.figure.caption}</figcaption> : null}
          </figure>
        ) : null}

        {question.type === 'numerical' ? (
          <div className="mt-3 rounded-xl border-2 border-primary bg-card px-3 py-2">
            <p className="text-[11px] font-semibold text-muted-foreground">{t('exam.attempt.yourAnswer')}</p>
            <p className="tabular text-lg font-semibold">{question.numericAnswer ? question.numericAnswer.value : '—'}</p>
          </div>
        ) : (
          <ul className="mt-3 space-y-1.5">
            {question.options.map((option) => {
              const isCorrect = question.correctKeys.includes(option.key);
              return (
                <li key={option.key} className={cn('flex items-center gap-2 rounded-xl border-2 px-2 py-1.5 text-[13px]', isCorrect ? 'border-primary bg-primary-soft' : 'border-border bg-card')}>
                  <span aria-hidden="true" className={cn('flex size-6 shrink-0 items-center justify-center text-[11px] font-semibold', multiple ? 'rounded-md' : 'rounded-full', isCorrect ? 'bg-primary text-primary-foreground' : 'bg-muted')}>
                    {option.key}
                  </span>
                  <span className="sr-only">{option.key}. </span>
                  <span className="min-w-0 flex-1">
                    {textOf(option.text).length > 0 ? <RichText as="span" value={option.text} /> : <span className="italic text-muted-foreground">{t('admin.editor.previewEmptyOption')}</span>}
                  </span>
                  {isCorrect ? <span className="shrink-0 text-[11px] font-bold text-primary-text">{t('admin.editor.correct')}</span> : null}
                </li>
              );
            })}
          </ul>
        )}
      </div>
    </section>
  );
}
