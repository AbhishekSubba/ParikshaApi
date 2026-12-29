import { daysBetween, istDay, todayIst } from '@/lib/ist';
import type { IsoDate, IsoDateTime } from '@/types';

/** When a follow-up is due, as the words a counsellor expects. Days are counted in Indian time. */
export type FollowUpWhen =
  | { kind: 'none' }
  | { kind: 'late'; days: number }
  | { kind: 'today'; at: Date }
  | { kind: 'tomorrow'; at: Date }
  | { kind: 'later'; at: Date };

export function followUpWhen(iso: IsoDateTime | null, today: IsoDate = todayIst()): FollowUpWhen {
  if (!iso) return { kind: 'none' };
  const at = new Date(iso);
  if (Number.isNaN(at.getTime())) return { kind: 'none' };
  const gap = daysBetween(today, istDay(iso));
  if (gap < 0) return { kind: 'late', days: -gap };
  if (gap === 0) return { kind: 'today', at };
  if (gap === 1) return { kind: 'tomorrow', at };
  return { kind: 'later', at };
}

export type WhenTone = 'destructive' | 'warning' | 'neutral';

/** Late is red, today is amber, anything else is plain. The chip always carries words as well, so colour is never the only signal. */
export function whenTone(when: FollowUpWhen): WhenTone {
  switch (when.kind) {
    case 'late':
      return 'destructive';
    case 'today':
      return 'warning';
    default:
      return 'neutral';
  }
}

/** True when the follow-up is today or already late, which is what "due" means on the Leads screen. */
export function isDue(when: FollowUpWhen): boolean {
  return when.kind === 'late' || when.kind === 'today';
}
