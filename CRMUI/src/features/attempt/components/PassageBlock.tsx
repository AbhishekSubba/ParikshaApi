import { useId, useState } from 'react';
import { ChevronDown, ChevronUp } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { RichText } from '@/components/exam/RichText';
import { cn } from '@/lib/cn';
import type { Passage } from '@/types';

export interface PassageSibling {
  id: string;
  number: number;
}

export interface PassageBlockProps {
  passage: Passage;
  /** Every question that uses this passage, in order. */
  siblings: PassageSibling[];
  currentId: string;
  onGoto: (id: string) => void;
}

/** A reading passage that stays above its questions, with quick buttons to jump between them. */
export function PassageBlock({ passage, siblings, currentId, onGoto }: PassageBlockProps) {
  const { t } = useTranslation();
  const bodyId = useId();
  const [open, setOpen] = useState(true);

  const first = siblings[0]?.number ?? 0;
  const last = siblings[siblings.length - 1]?.number ?? first;

  return (
    <div className="space-y-3">
      <div className="rounded-xl border bg-card">
        <button
          type="button"
          aria-expanded={open}
          aria-controls={bodyId}
          onClick={() => setOpen((value) => !value)}
          className={cn('flex min-h-11 w-full items-center justify-between bg-muted px-3 text-left text-sm font-semibold', open ? 'rounded-t-xl border-b' : 'rounded-xl')}
        >
          <span>{t('exam.attempt.passage', { from: first, to: last })}</span>
          {open ? <ChevronUp className="size-[18px]" aria-hidden="true" /> : <ChevronDown className="size-[18px]" aria-hidden="true" />}
        </button>
        {open ? (
          <div id={bodyId}>
            <RichText value={passage.body} className="px-3 py-2.5 text-sm leading-5" />
          </div>
        ) : null}
      </div>

      <ul aria-label={t('exam.attempt.passageQuestions')} className="flex flex-wrap gap-1.5">
        {siblings.map((sibling) => {
          const current = sibling.id === currentId;
          return (
            <li key={sibling.id}>
              <button
                type="button"
                onClick={() => onGoto(sibling.id)}
                aria-current={current ? 'true' : undefined}
                className={cn(
                  'tabular min-h-10 rounded-full border px-4 text-[13px]',
                  current ? 'border-2 border-primary bg-primary-soft font-semibold text-primary-text' : 'border-input bg-card font-medium',
                )}
              >
                {t('exam.attempt.qShort', { number: sibling.number })}
              </button>
            </li>
          );
        })}
      </ul>
    </div>
  );
}
