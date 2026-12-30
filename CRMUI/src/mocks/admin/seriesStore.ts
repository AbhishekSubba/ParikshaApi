import { ApiError } from '@/api/errors';
import { getExamPreset } from '@/config/exams';
import type {
  AdminSeries,
  AdminSeriesList,
  Coupon,
  CreateCouponRequest,
  CreateSeriesRequest,
  Id,
  SeriesTestPreview,
  TestSeries,
  TestSeriesDetail,
  UpdatePricingRequest,
  UpdateSeriesRequest,
} from '@/types';
import { deletedIds } from '../deleted';
import { seriesList } from '../series';
import { daysFromToday, todayIst } from './dates';
import { overlay, persist, type SeriesChanges } from './store';

/** Coupons the demo starts with. The first three are on the design board. */
const baseCoupons: Record<Id, Coupon[]> = {
  'ser-jee-main-2027': [
    { code: 'EARLYBIRD', amountOff: 500, used: 120 },
    { code: 'DIWALI26', percentOff: 10, used: 86, endsOn: '2026-11-15' },
    { code: 'STUDENT10', percentOff: 10, used: 64 },
  ],
  'ser-neet-ug-2027': [
    { code: 'NEETFIRST', amountOff: 300, used: 88, endsOn: daysFromToday(20) },
    { code: 'STUDENT10', percentOff: 10, used: 41 },
  ],
  'ser-ssc-cgl-tier-1': [{ code: 'SSCSAVE50', amountOff: 50, used: 212 }],
};

/** Money taken in this year, for the line above the table. It does not come from the series list. */
const EARNED_THIS_YEAR = 3_840_000;

function slugify(text: string): string {
  return text
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '');
}

/** Tests that were made in this browser for a series. They decide whether a new series has anything to sell. */
function testCountOfCreated(seriesId: Id): number {
  const { created, edited } = overlay().tests;
  const ids = new Set<Id>();
  for (const record of [...created, ...Object.values(edited)]) {
    if (record.draft.seriesId === seriesId) ids.add(record.id);
  }
  return ids.size;
}

function couponsOf(seriesId: Id): Coupon[] {
  return [...(baseCoupons[seriesId] ?? []), ...(overlay().series.coupons[seriesId] ?? [])];
}

function withChanges<T extends TestSeries>(series: T): T {
  const changes: SeriesChanges | undefined = overlay().series.edited[series.id];
  return changes ? { ...series, ...changes } : series;
}

/** Every series, with changes made in this browser. */
export function adminSeries(withDeleted = false): AdminSeries[] {
  const base = seriesList.map((series) => ({ ...withChanges(series), coupons: couponsOf(series.id) }));
  const created = overlay().series.created.map((series) => ({
    ...withChanges(series),
    testCount: testCountOfCreated(series.id),
    coupons: couponsOf(series.id),
  }));
  const gone = withDeleted ? new Set<Id>() : deletedIds('series');
  return [...created, ...base].filter((series) => !gone.has(series.id));
}

export function listAdminSeries(): AdminSeriesList {
  const items = adminSeries();
  return {
    items,
    summary: {
      seriesCount: items.length,
      enrolments: items.reduce((sum, series) => sum + series.enrolled, 0),
      earnedThisYear: EARNED_THIS_YEAR,
    },
  };
}

export function findAdminSeries(id: Id): AdminSeries | undefined {
  return adminSeries().find((series) => series.id === id);
}

function notFound(): ApiError {
  return new ApiError(404, { code: 'SERIES_NOT_FOUND', message: 'We could not find this series. It may have been removed.' });
}

function invalid(details: Record<string, string[]>): ApiError {
  return new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Some fields need your attention.', details });
}

function pricingProblems(request: { price: number; mrp: number; validityMonths: number }): Record<string, string[]> {
  const details: Record<string, string[]> = {};
  if (!Number.isFinite(request.price) || request.price < 1) details.price = ['Enter a selling price of at least ₹1.'];
  if (!Number.isFinite(request.mrp) || request.mrp < request.price) details.mrp = ['The MRP cannot be lower than the selling price.'];
  if (!Number.isInteger(request.validityMonths) || request.validityMonths < 1 || request.validityMonths > 36) {
    details.validityMonths = ['Choose between 1 and 36 months.'];
  }
  return details;
}

export function updatePricing(id: Id, request: UpdatePricingRequest): AdminSeries {
  const series = findAdminSeries(id);
  if (!series) throw notFound();
  const details = pricingProblems(request);
  if (series.kind === 'previous-year') details.price = ['Previous-year papers are free for everyone, so they have no price.'];
  if (!Number.isInteger(request.freeTestCount) || request.freeTestCount < 0 || request.freeTestCount > Math.max(series.testCount, 1)) {
    details.freeTestCount = [`Choose between 0 and ${Math.max(series.testCount, 1)} free tests.`];
  }
  if (Object.keys(details).length > 0) throw invalid(details);

  overlay().series.edited[id] = { ...overlay().series.edited[id], ...request };
  persist();
  const updated = findAdminSeries(id);
  if (!updated) throw notFound();
  return updated;
}

export function updateSeries(id: Id, request: UpdateSeriesRequest): AdminSeries {
  const series = findAdminSeries(id);
  if (!series) throw notFound();
  const details: Record<string, string[]> = {};
  if (request.name.trim().length < 5) details.name = ['Use at least 5 characters.'];
  if (request.tagline.trim().length === 0) details.tagline = ['Write one line that tells students what they get.'];
  if (request.status === 'published' && series.status !== 'published' && series.testCount === 0) {
    details.status = ['Add at least one test to this series before you publish it.'];
  }
  if (Object.keys(details).length > 0) throw invalid(details);

  overlay().series.edited[id] = { ...overlay().series.edited[id], name: request.name.trim(), tagline: request.tagline.trim(), status: request.status };
  persist();
  const updated = findAdminSeries(id);
  if (!updated) throw notFound();
  return updated;
}

export function createSeries(request: CreateSeriesRequest): AdminSeries {
  const isFree = request.kind === 'previous-year';
  const details = isFree ? {} : pricingProblems(request);
  if (request.name.trim().length < 5) details.name = ['Use at least 5 characters.'];
  const slug = slugify(request.name);
  if (slug.length === 0 || adminSeries().some((series) => series.slug === slug)) {
    details.name = ['There is already a series with this name. Use a different name.'];
  }
  if (Object.keys(details).length > 0) throw invalid(details);

  const preset = getExamPreset(request.exam);
  const created: AdminSeries = {
    id: `ser-${slug}`,
    slug,
    name: request.name.trim(),
    exam: request.exam,
    kind: request.kind,
    tagline: `Practice papers in the ${preset.shortName} pattern.`,
    testCount: 0,
    freeTestCount: 0,
    price: isFree ? 0 : request.price,
    mrp: isFree ? 0 : request.mrp,
    validityMonths: isFree ? 36 : request.validityMonths,
    status: 'draft',
    enrolled: 0,
    features: [`Papers in the ${preset.shortName} pattern`, 'Rank and percentile after every test', 'Written solution for every question'],
    languages: preset.languages,
    testSummary: 'No tests yet',
    nextTestAt: null,
    startsAt: null,
    coupons: [],
  };
  overlay().series.created = [created, ...overlay().series.created];
  persist();
  return created;
}

export function createCoupon(seriesId: Id, request: CreateCouponRequest): AdminSeries {
  const series = findAdminSeries(seriesId);
  if (!series) throw notFound();
  const code = request.code.trim().toUpperCase();
  const details: Record<string, string[]> = {};
  if (!/^[A-Z0-9]{4,16}$/.test(code)) {
    details.code = ['Use 4 to 16 letters and numbers, with no spaces.'];
  } else if (adminSeries().some((item) => item.coupons.some((coupon) => coupon.code === code))) {
    details.code = ['This code is already in use. Choose a different one.'];
  }
  if (request.kind === 'percent' && (request.value < 1 || request.value > 90)) details.value = ['Choose a discount between 1% and 90%.'];
  if (request.kind === 'amount' && (request.value < 1 || request.value >= series.price)) {
    details.value = [`Choose an amount between ₹1 and ₹${series.price - 1}.`];
  }
  if (request.endsOn && request.endsOn < todayIst()) details.endsOn = ['The end date cannot be in the past.'];
  if (Object.keys(details).length > 0) throw invalid(details);

  const coupon: Coupon = {
    code,
    used: 0,
    ...(request.kind === 'percent' ? { percentOff: request.value } : { amountOff: request.value }),
    ...(request.endsOn ? { endsOn: request.endsOn } : {}),
  };
  const state = overlay().series.coupons;
  state[seriesId] = [...(state[seriesId] ?? []), coupon];
  persist();
  const updated = findAdminSeries(seriesId);
  if (!updated) throw notFound();
  return updated;
}

// ------------------------------------------------------------------ What the public pages show

/** The public list: published series only, with the prices the admin has set. */
export function publicSeriesList(): TestSeries[] {
  return adminSeries()
    .filter((series) => series.status === 'published')
    .map(({ coupons: _coupons, ...series }) => series);
}

/** Applies price changes to a public series detail. A series that is not published is not shown. */
export function applyToPublicDetail(detail: TestSeriesDetail): TestSeriesDetail | undefined {
  const current = findAdminSeries(detail.id);
  if (!current || current.status !== 'published') return undefined;
  const { coupons: _coupons, ...series } = current;
  return { ...detail, ...series };
}

/** A series made in the admin has no stored description. Its page is built from the tests assigned to it. */
export function publicDetailForCreated(slug: string): TestSeriesDetail | undefined {
  const series = overlay().series.created.map((item) => ({ ...withChanges(item), coupons: couponsOf(item.id) })).find((item) => item.slug === slug);
  if (!series || series.status !== 'published') return undefined;
  const { coupons: _coupons, ...plain } = series;
  const { created, edited } = overlay().tests;
  const records = new Map([...created, ...Object.values(edited)].map((record) => [record.id, record] as const));
  const tests: SeriesTestPreview[] = [...records.values()]
    .filter((record) => record.draft.seriesId === series.id && record.draft.opensAt && record.status !== 'draft')
    .map((record, index) => ({
      id: record.id,
      name: record.draft.name,
      kind: 'full' as const,
      isFree: plain.kind === 'previous-year' || index < plain.freeTestCount,
      opensAt: record.draft.opensAt ?? new Date().toISOString(),
      closesAt: record.closesAt ?? null,
      questionCount: record.draft.sections.reduce((sum, section) => sum + section.questionCount, 0),
      durationMinutes: record.draft.durationMinutes,
    }));
  return { ...plain, testCount: tests.length, description: series.tagline, tests };
}
