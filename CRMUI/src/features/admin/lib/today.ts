import { TIME_ZONE } from '@/config/constants';

const formatter = new Intl.DateTimeFormat('en-CA', { timeZone: TIME_ZONE, year: 'numeric', month: '2-digit', day: '2-digit' });

/** Today's date in Indian time, written "2026-12-03". It sorts and compares as plain text. */
export function todayInIndia(): string {
  return formatter.format(new Date());
}
