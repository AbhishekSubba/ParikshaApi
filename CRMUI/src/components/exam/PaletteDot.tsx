import type { ReactNode } from 'react';
import { Check } from 'lucide-react';
import type { PaletteStatus } from '@/types';
import { cn } from '@/lib/cn';

/**
 * One dot of the question palette. The status shows in three ways at once, so colour is never the only signal:
 *   not visited       white square with a grey border
 *   not answered      orange, rounded on top
 *   answered          green, rounded on the bottom
 *   marked            purple circle
 *   answered + marked purple circle with a green tick badge
 */
const statusClass: Record<PaletteStatus, string> = {
  'not-visited': 'rounded-lg border-input bg-card text-foreground',
  'not-answered': 'rounded-b rounded-t-xl border-warning bg-warning text-white',
  answered: 'rounded-b-xl rounded-t border-success bg-success text-white',
  marked: 'rounded-full border-marked bg-marked text-white',
  'answered-marked': 'rounded-full border-marked bg-marked text-white',
};

export interface PaletteDotProps {
  status: PaletteStatus;
  /** Usually the question number. Leave empty for a decorative dot. */
  children?: ReactNode;
  className?: string;
}

export function PaletteDot({ status, children, className }: PaletteDotProps) {
  return (
    <span
      className={cn(
        'relative inline-flex h-8 w-8 items-center justify-center border-2 text-xs font-bold tabular',
        statusClass[status],
        className,
      )}
    >
      {children}
      {status === 'answered-marked' ? (
        <span
          aria-hidden="true"
          className="absolute -bottom-1.5 -right-1.5 flex size-4 items-center justify-center rounded-full border-2 border-card bg-success text-white"
        >
          <Check className="size-2.5" strokeWidth={4} />
        </span>
      ) : null}
    </span>
  );
}
