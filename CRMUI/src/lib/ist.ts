import { TIME_ZONE } from '@/config/constants';
import type { IsoDate, IsoDateTime } from '@/types';

/** Dates and times in India. Every date in the app is a calendar date in Indian time, written "2026-12-03". */

const dayFormatter = new Intl.DateTimeFormat('en-CA', { timeZone: TIME_ZONE, year: 'numeric', month: '2-digit', day: '2-digit' });

const inputParts = new Intl.DateTimeFormat('en-CA', {
  timeZone: TIME_ZONE,
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
});

/** Today in Indian time. */
export function todayIst(): IsoDate {
  return dayFormatter.format(new Date());
}

/** The Indian calendar day an instant falls on. */
export function istDay(iso: IsoDateTime): IsoDate {
  return dayFormatter.format(new Date(iso));
}

/** The date some days after (or before, when negative) another date. */
export function addDays(date: IsoDate, days: number): IsoDate {
  const [year = '1970', month = '1', day = '1'] = date.split('-');
  return new Date(Date.UTC(Number(year), Number(month) - 1, Number(day) + days)).toISOString().slice(0, 10);
}

/** How many calendar days from one date to another. Negative when `to` is earlier. */
export function daysBetween(from: IsoDate, to: IsoDate): number {
  const day = (date: IsoDate): number => {
    const [year = '1970', month = '1', dayOfMonth = '1'] = date.split('-');
    return Math.round(Date.UTC(Number(year), Number(month) - 1, Number(dayOfMonth)) / 86_400_000);
  };
  return day(to) - day(from);
}

/** The Monday of the week a date is in. Weeks run Monday to Sunday. */
export function mondayOf(date: IsoDate): IsoDate {
  const [year = '1970', month = '1', day = '1'] = date.split('-');
  const weekday = new Date(Date.UTC(Number(year), Number(month) - 1, Number(day))).getUTCDay();
  return addDays(date, -((weekday + 6) % 7));
}

/** True for "2026-12-07", and false for "2026-13-45" or anything that is not a real date. */
export function isRealDate(text: string): boolean {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(text)) return false;
  const [year = '0', month = '0', day = '0'] = text.split('-');
  const date = new Date(Date.UTC(Number(year), Number(month) - 1, Number(day)));
  return date.toISOString().slice(0, 10) === text;
}

/** An instant as the "date and time" field wants it, in Indian time: "2026-12-13T09:00". Empty when there is no time yet. */
export function toLocalInput(iso: string | null): string {
  if (!iso) return '';
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) return '';
  const value = Object.fromEntries(inputParts.formatToParts(date).map((part) => [part.type, part.value]));
  return `${value.year}-${value.month}-${value.day}T${value.hour}:${value.minute}`;
}

/**
 * What the person typed in the "date and time" field, read as Indian time, as an instant.
 * India has no summer time, so the offset never changes.
 */
export function fromLocalInput(text: string): string | null {
  if (!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}$/.test(text)) return null;
  const date = new Date(`${text}:00+05:30`);
  return Number.isNaN(date.getTime()) ? null : date.toISOString();
}
