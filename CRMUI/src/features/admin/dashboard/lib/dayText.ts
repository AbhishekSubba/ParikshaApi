import { LOCALE, TIME_ZONE } from '@/config/constants';

export type DayPart = 'morning' | 'afternoon' | 'evening';

/** Which greeting fits the hour in India: before noon, before five in the evening, or later. */
export function dayPartOf(now: Date): DayPart {
  const hour = Number(new Intl.DateTimeFormat(LOCALE, { hour: 'numeric', hour12: false, timeZone: TIME_ZONE }).format(now)) % 24;
  if (hour < 12) return 'morning';
  if (hour < 17) return 'afternoon';
  return 'evening';
}

/** "Wednesday 2 Dec 2026" */
export function longDate(now: Date): string {
  return new Intl.DateTimeFormat(LOCALE, { weekday: 'long', day: 'numeric', month: 'short', year: 'numeric', timeZone: TIME_ZONE }).format(now).replace(',', '');
}

/** The first word of a name, for "Good morning, Neha". */
export function firstName(name: string): string {
  return name.trim().split(/\s+/)[0] ?? '';
}

/** "3890" becomes "3.9k" and "950" stays "950". Used above the bars of the attempts chart. */
export function shortCount(value: number): string {
  if (value < 1000) return String(value);
  return `${(value / 1000).toFixed(1).replace(/\.0$/, '')}k`;
}

/** "2026-11-19" becomes 19. The chart labels each bar with the day of the month. */
export function dayOfMonth(date: string): number {
  return Number(date.slice(8, 10));
}
