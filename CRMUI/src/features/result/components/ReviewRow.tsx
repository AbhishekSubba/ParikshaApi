import { useId } from 'react';
import { Bookmark, ChevronDown } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Badge } from '@/components/ui/badge';
import { cn } from '@/lib/cn';
import { formatMarks, formatMinSec } from '@/lib/format';
import type { Passage, ReviewQuestion } from '@/types';
import { outcomeLook } from '../lib/outcome';
import { ReviewDetail } from './ReviewDetail';

export interface ReviewRowProps {
  attemptId: string;
  question: ReviewQuestion;
  open: boolean;
  /** True while printing: every solution is shown, whatever the screen had open. */
  expandForPrint: boolean;
  passage: Passage | undefined;
  passageSiblings: { id: string; number: number }[];
  onToggle: (id: string) => void;
  onGotoQuestion: (id: string) => void;
  onReport: (question: ReviewQuestion) => void;
}

export function ReviewRow({ attemptId, question, open, expandForPrint, passage, passageSiblings, onToggle, onGotoQuestion, onReport }: ReviewRowProps) {
  const { t } = useTranslation();
  const detailId = useId();
  const look = outcomeLook[question.outcome];
  const shown = open || expandForPrint;
  const marksTone =
    question.marks > 0 ? 'text-success-text' : question.marks < 0 ? 'text-destructive-text' : 'text-muted-foreground';

  return (
    <li id={`review-${question.id}`} className="scroll-mt-32 overflow-hidden rounded-2xl border bg-card">
      <h3>
        <button
          type="button"
          aria-expanded={shown}
          aria-controls={shown ? detailId : undefined}
          onClick={() => onToggle(question.id)}
          className="flex min-h-16 w-full items-center gap-3 px-3 py-2.5 text-left hover:bg-muted sm:px-4"
        >
          <span aria-hidden="true" className={cn('flex size-9 shrink-0 items-center justify-center rounded-full', look.marker)}>
            <look.icon className="size-5" />
          </span>
          <span className="min-w-0 flex-1">
            <span className="block truncate text-sm font-bold">
              {t('exam.attempt.qShort', { number: question.number })} · {question.topic}
            </span>
            <span className="mt-0.5 flex flex-wrap items-center gap-x-2 gap-y-1">
              <Badge tone={look.tone}>{t(`result.outcome.${question.outcome}`)}</Badge>
              <span className="tabular text-xs text-muted-foreground">
                {question.subject} · {formatMinSec(question.timeSeconds)}
              </span>
              {question.bookmarkId ? (
                <span className="inline-flex items-center gap-1 text-xs font-semibold text-primary-text">
                  <Bookmark className="size-3 fill-current" aria-hidden="true" />
                  {t('result.review.saved')}
                </span>
              ) : null}
            </span>
          </span>
          <span className={cn('tabular shrink-0 text-sm font-bold', marksTone)}>{formatMarks(question.marks)}</span>
          <ChevronDown className={cn('size-5 shrink-0 text-muted-foreground transition-transform print:hidden', shown && 'rotate-180')} aria-hidden="true" />
        </button>
      </h3>
      {shown ? (
        <div id={detailId} role="region" aria-label={t('result.review.detailLabel', { number: question.number })}>
          <ReviewDetail
            attemptId={attemptId}
            question={question}
            passage={passage}
            passageSiblings={passageSiblings}
            onGotoQuestion={onGotoQuestion}
            onReport={onReport}
          />
        </div>
      ) : null}
    </li>
  );
}
