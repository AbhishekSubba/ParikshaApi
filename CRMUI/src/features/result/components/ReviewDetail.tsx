import { Bookmark, Clock, Flag } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { RichText } from '@/components/exam/RichText';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { errorMessage } from '@/api/errors';
import { useAuth } from '@/hooks/useAuth';
import { cn } from '@/lib/cn';
import { formatMarks, formatMinSec } from '@/lib/format';
import { FigureViewer } from '@/features/attempt/components/FigureViewer';
import { PassageBlock } from '@/features/attempt/components/PassageBlock';
import { QuestionMeta } from '@/features/attempt/components/QuestionMeta';
import type { Passage, ReviewQuestion } from '@/types';
import { outcomeLook } from '../lib/outcome';
import { useToggleBookmark } from '../queries';
import { AnswerOptions, NumericComparison } from './AnswerOptions';

export interface ReviewDetailProps {
  attemptId: string;
  question: ReviewQuestion;
  passage: Passage | undefined;
  /** Every question that uses the same passage, in order. */
  passageSiblings: { id: string; number: number }[];
  onGotoQuestion: (id: string) => void;
  onReport: (question: ReviewQuestion) => void;
}

const difficultyTone = { easy: 'success', medium: 'warning', hard: 'destructive' } as const;

/** What opens under a row of the review: the question, both answers and the worked solution. */
export function ReviewDetail({ attemptId, question, passage, passageSiblings, onGotoQuestion, onReport }: ReviewDetailProps) {
  const { t } = useTranslation();
  const { user } = useAuth();
  const toggle = useToggleBookmark(attemptId);
  const look = outcomeLook[question.outcome];
  const saved = Boolean(question.bookmarkId);
  const answered = question.yourKeys.length > 0 || question.yourNumeric.trim().length > 0;

  function toggleBookmark(): void {
    toggle.mutate(
      { questionId: question.id, bookmarkId: question.bookmarkId },
      {
        onSuccess: (nextId) => toast.success(t(nextId ? 'result.review.bookmarked' : 'result.review.unbookmarked')),
        onError: (error) => toast.error(errorMessage(error)),
      },
    );
  }

  return (
    <div className="space-y-4 border-t px-3 py-4 sm:px-4">
      <div className="flex flex-wrap items-center gap-2">
        <QuestionMeta type={question.type} marking={question.marking} />
        <Badge tone={difficultyTone[question.difficulty]}>{t(`result.difficulty.${question.difficulty}`)}</Badge>
        <Badge tone="neutral" className="tabular">
          <Clock className="size-3" aria-hidden="true" />
          {t('result.review.timeSpent', { time: formatMinSec(question.timeSeconds) })}
        </Badge>
      </div>

      {passage ? <PassageBlock passage={passage} siblings={passageSiblings} currentId={question.id} onGoto={onGotoQuestion} /> : null}

      <RichText value={question.stem} className="text-base leading-6" />
      {question.figure ? <FigureViewer figure={question.figure} /> : null}

      <div className="flex flex-wrap items-center gap-2" aria-live="polite">
        <Badge tone={look.tone}>
          <look.icon className="size-3" aria-hidden="true" />
          {t(`result.outcome.${question.outcome}`)}
        </Badge>
        <p className="tabular text-sm font-bold">{t('result.review.marksGiven', { marks: formatMarks(question.marks) })}</p>
        {!answered ? <p className="text-sm text-muted-foreground">{t('result.review.notAnswered')}</p> : null}
      </div>

      {question.type === 'numerical' ? <NumericComparison question={question} /> : <AnswerOptions question={question} />}

      <div className="rounded-xl bg-muted p-3 sm:p-4">
        <h4 className="text-sm font-bold">{t('result.review.solution')}</h4>
        <RichText value={question.solution} className="mt-1.5 text-sm leading-6" />
      </div>

      {/* Saving and reporting need an account. */}
      {user ? (
        <div className="flex flex-wrap gap-2 print:hidden">
          <Button
            variant="secondary"
            size="sm"
            aria-pressed={saved}
            loading={toggle.isPending}
            onClick={toggleBookmark}
            className={cn(saved && 'border-primary bg-primary-soft text-primary-text')}
          >
            <Bookmark className={cn(saved && 'fill-current')} aria-hidden="true" />
            {t(saved ? 'result.review.saved' : 'result.review.save')}
          </Button>
          <Button variant="ghost" size="sm" onClick={() => onReport(question)}>
            <Flag aria-hidden="true" />
            {t('result.review.report')}
          </Button>
        </div>
      ) : null}
    </div>
  );
}
