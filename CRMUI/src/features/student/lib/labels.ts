import type { TFunction } from 'i18next';
import { formatDay } from '@/lib/format';
import type { EnrolledSeries } from '@/types';

/** 180 becomes "3 hours", 45 becomes "45 minutes", 150 becomes "2 hours 30 minutes". */
export function durationLabel(t: TFunction, totalMinutes: number): string {
  const hours = Math.floor(totalMinutes / 60);
  const minutes = totalMinutes % 60;
  const parts: string[] = [];
  if (hours > 0) parts.push(t('student.duration.hours', { count: hours }));
  if (minutes > 0 || hours === 0) parts.push(t('student.duration.minutes', { count: minutes }));
  return parts.join(' ');
}

/** The line under a series progress bar: what to take next, and when. */
export function seriesNextNote(t: TFunction, series: EnrolledSeries): string {
  const next = series.next;
  if (!next) return t('student.dashboard.allDone');
  if (next.status === 'live') return t('student.dashboard.nextOpen', { name: next.name });
  if (next.status === 'in-progress') return t('student.dashboard.nextInProgress', { name: next.name });
  return t('student.dashboard.nextOn', { name: next.name, when: formatDay(next.opensAt) });
}
