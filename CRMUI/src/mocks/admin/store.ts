import { STORAGE_KEYS } from '@/config/constants';
import { readJson, writeJson } from '@/lib/storage';
import type { AdminSeries, Batch, Coupon, Id, IsoDate, IsoDateTime, ReviewStatus, Student, TestDraft, TestStatus } from '@/types';

/** A test as stored: the builder's fields plus what the server adds. */
export interface TestRecord {
  id: Id;
  status: TestStatus;
  registered: number;
  updatedBy: string;
  updatedAt: IsoDate;
  /** Where it stands in the checking. Left out: approved for a test students can see, otherwise a draft. */
  review?: ReviewStatus;
  reviewNote?: string;
  reviewedBy?: string;
  submittedAt?: string;
  closesAt?: IsoDateTime;
  draft: TestDraft;
}

/** The part of a series an admin can change after it exists. */
export type SeriesChanges = Partial<Pick<AdminSeries, 'name' | 'tagline' | 'status' | 'price' | 'mrp' | 'validityMonths' | 'freeTestCount'>>;

/**
 * Everything the admin screens change in this browser, kept in one localStorage entry.
 * The generated starting data never changes. These are the differences on top of it.
 * The real API keeps all of this in its database.
 */
export interface AdminOverlay {
  tests: { created: TestRecord[]; edited: Record<Id, TestRecord> };
  series: { created: AdminSeries[]; edited: Record<Id, SeriesChanges>; coupons: Record<Id, Coupon[]> };
  students: { created: Student[]; batchOf: Record<Id, Id | null>; joinedOn: Record<Id, IsoDate> };
  batches: { created: Batch[]; seriesOf: Record<Id, { id: Id; name: string }[]> };
  /** Rows that failed in the last Excel import, for the "needs your attention" list. */
  lastImportErrorRows: number;
}

const emptyOverlay = (): AdminOverlay => ({
  tests: { created: [], edited: {} },
  series: { created: [], edited: {}, coupons: {} },
  students: { created: [], batchOf: {}, joinedOn: {} },
  batches: { created: [], seriesOf: {} },
  lastImportErrorRows: 8,
});

let current: AdminOverlay | undefined;

export function overlay(): AdminOverlay {
  if (!current) {
    const saved = readJson<Partial<AdminOverlay>>(STORAGE_KEYS.mockAdmin, {});
    const empty = emptyOverlay();
    current = {
      tests: { ...empty.tests, ...saved.tests },
      series: { ...empty.series, ...saved.series },
      students: { ...empty.students, ...saved.students },
      batches: { ...empty.batches, ...saved.batches },
      lastImportErrorRows: saved.lastImportErrorRows ?? empty.lastImportErrorRows,
    };
  }
  return current;
}

export function persist(): void {
  writeJson(STORAGE_KEYS.mockAdmin, overlay());
}

/** Clears this browser's changes. Used by the checks of the mock. */
export function resetAdminStore(): void {
  current = emptyOverlay();
  persist();
}
