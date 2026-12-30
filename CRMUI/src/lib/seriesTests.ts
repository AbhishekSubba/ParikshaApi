import type { SeriesTestPreview } from '@/types';

export function hasClosed(test: SeriesTestPreview, now = Date.now()): boolean {
  return test.closesAt !== null && Date.parse(test.closesAt) <= now;
}

export function isOpenNow(test: SeriesTestPreview, now = Date.now()): boolean {
  return Date.parse(test.opensAt) <= now && !hasClosed(test, now);
}
