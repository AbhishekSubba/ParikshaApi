import { useTranslation } from 'react-i18next';
import type { PaletteStatus } from '@/types';
import { cn } from '@/lib/cn';
import { PaletteDot } from './PaletteDot';

export interface PaletteItem {
  id: string;
  number: number;
  status: PaletteStatus;
}

/** The i18n key under exam.palette.status for each status. */
const statusKey: Record<PaletteStatus, string> = {
  'not-visited': 'notVisited',
  'not-answered': 'notAnswered',
  answered: 'answered',
  marked: 'marked',
  'answered-marked': 'answeredMarked',
};

export interface QuestionPaletteProps {
  items: PaletteItem[];
  currentId: string;
  onSelect: (id: string) => void;
  /** Names the group for screen readers, for example "Physics questions". */
  label: string;
  className?: string;
}

/**
 * The grid of question numbers. Every button says its number, its status and whether it is the current question
 * in words for screen readers. The status also shows as a shape (see PaletteDot) and the current question as a ring.
 */
export function QuestionPalette({ items, currentId, onSelect, label, className }: QuestionPaletteProps) {
  const { t } = useTranslation();

  return (
    <ul aria-label={label} className={cn('grid grid-cols-5 gap-x-2.5 gap-y-3 p-1', className)}>
      {items.map((item) => {
        const current = item.id === currentId;
        const description = t('exam.palette.question', { number: item.number, status: t(`exam.palette.status.${statusKey[item.status]}`) });
        return (
          <li key={item.id} className="flex">
            <button
              type="button"
              onClick={() => onSelect(item.id)}
              aria-label={current ? `${description}, ${t('exam.palette.current')}` : description}
              aria-current={current ? 'true' : undefined}
              className="flex w-full items-center justify-center rounded-lg"
            >
              <PaletteDot
                status={item.status}
                className={cn('h-11 w-full text-[15px]', current && 'ring-[3px] ring-primary ring-offset-2 ring-offset-card')}
              >
                {item.number}
              </PaletteDot>
            </button>
          </li>
        );
      })}
    </ul>
  );
}

export interface PaletteLegendProps {
  /** How many questions are in each status. Leave out to show the shapes without numbers. */
  counts?: Record<PaletteStatus, number>;
  className?: string;
}

const legendOrder: readonly PaletteStatus[] = ['answered', 'not-answered', 'not-visited', 'marked', 'answered-marked'];

/** What each shape means. Shown on the instructions screen and next to the palette. */
export function PaletteLegend({ counts, className }: PaletteLegendProps) {
  const { t } = useTranslation();

  return (
    <ul className={cn('grid grid-cols-2 gap-x-2 gap-y-2.5 text-sm', className)}>
      {legendOrder.map((status) => (
        <li key={status} className="flex items-center gap-2">
          <PaletteDot status={status} className="size-7 text-xs">
            {counts ? counts[status] : null}
          </PaletteDot>
          <span>{t(`exam.palette.legend.${statusKey[status]}`)}</span>
        </li>
      ))}
    </ul>
  );
}
