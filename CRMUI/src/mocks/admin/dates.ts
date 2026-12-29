import { TIME_ZONE } from '@/config/constants';
import type { IsoDate } from '@/types';

const dayFormatter = new Intl.DateTimeFormat('en-CA', { timeZone: TIME_ZONE, year: 'numeric', month: '2-digit', day: '2-digit' });

/** Today in Indian time as "2026-12-02". */
export function todayIst(): IsoDate {
  return dayFormatter.format(new Date());
}

/** The calendar date some days before or after today, in Indian time. */
export function daysFromToday(days: number): IsoDate {
  const [year = '1970', month = '1', day = '1'] = todayIst().split('-');
  return new Date(Date.UTC(Number(year), Number(month) - 1, Number(day) + days)).toISOString().slice(0, 10);
}
