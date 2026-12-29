import { TIME_ZONE } from '@/config/constants';

const dayFormatter = new Intl.DateTimeFormat('en-CA', { timeZone: TIME_ZONE, year: 'numeric', month: '2-digit', day: '2-digit' });

function dayNumber(date: Date): number {
  const [year = '1970', month = '1', day = '1'] = dayFormatter.format(date).split('-');
  return Math.floor(Date.UTC(Number(year), Number(month) - 1, Number(day)) / 86_400_000);
}

export type LastActive =
  | { kind: 'never' }
  | { kind: 'today'; at: Date }
  | { kind: 'yesterday' }
  | { kind: 'days'; days: number }
  | { kind: 'date'; at: Date };

/**
 * When a student last used the app, as the words an admin expects: "Today, 9:14 am", "Yesterday", "3 days ago",
 * and a date once it is more than two weeks. Days are counted in Indian time.
 */
export function lastActiveOf(iso: string | null, now: Date): LastActive {
  if (!iso) return { kind: 'never' };
  const at = new Date(iso);
  if (Number.isNaN(at.getTime())) return { kind: 'never' };
  const days = dayNumber(now) - dayNumber(at);
  if (days <= 0) return { kind: 'today', at };
  if (days === 1) return { kind: 'yesterday' };
  if (days < 14) return { kind: 'days', days };
  return { kind: 'date', at };
}
