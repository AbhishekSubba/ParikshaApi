import type { Id, IsoDate, IsoDateTime } from './common';
import type { ExamId } from './exam';

/** "previous-year" papers are free for everyone. A "test-series" is sold. */
export type SeriesKind = 'test-series' | 'previous-year';

export type SeriesStatus = 'draft' | 'published' | 'archived';

export interface TestSeries {
  id: Id;
  /** Used in the public URL: /test-series/jee-main-2027 */
  slug: string;
  name: string;
  exam: ExamId;
  kind: SeriesKind;
  tagline: string;
  testCount: number;
  freeTestCount: number;
  /** Selling price in rupees, GST included. */
  price: number;
  /** Maximum retail price in rupees. */
  mrp: number;
  validityMonths: number;
  status: SeriesStatus;
  enrolled: number;
  features: string[];
  languages: ('en' | 'hi')[];
  /** One line for the card, for example "25 full tests and 60 chapter tests". */
  testSummary: string;
  /** When the next test opens. Null while the series has not started, or when every test is already open. */
  nextTestAt: IsoDateTime | null;
  /** Set only while the series has not started yet. */
  startsAt: IsoDateTime | null;
}

export type SeriesTestKind = 'full' | 'chapter' | 'sectional';

/** A test as shown on the public series page, before anyone has bought the series. */
export interface SeriesTestPreview {
  id: Id;
  name: string;
  kind: SeriesTestKind;
  /** Free tests can be attempted without buying. */
  isFree: boolean;
  opensAt: IsoDateTime;
  /** When it stops taking new students. Null when it stays open. */
  closesAt: IsoDateTime | null;
  questionCount: number;
  durationMinutes: number;
}

export interface TestSeriesDetail extends TestSeries {
  description: string;
  tests: SeriesTestPreview[];
}

/** A plan on the pricing page. */
export interface PricingPlan {
  id: Id;
  name: string;
  /** Small chip next to the name, for example "Best value". */
  tag: string;
  summary: string;
  /** Rupees, GST included. */
  price: number;
  /** Text under the price, for example "for 12 months". */
  priceNote: string;
  features: string[];
  highlighted: boolean;
  cta: string;
  /** "browse" sends the person to the series list. "buy" sends them to sign in and then pay. */
  action: 'browse' | 'buy';
}

export interface Coupon {
  code: string;
  /** Exactly one of these is set. */
  percentOff?: number;
  amountOff?: number;
  used: number;
  endsOn?: IsoDate;
}

export interface Enrolment {
  seriesId: Id;
  studentId: Id;
  completedTests: number;
  validTill: IsoDate;
}
