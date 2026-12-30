import type { Id, IsoDate, IsoDateTime, PageQuery, Paged, RichText } from './common';
import type { Difficulty, ExamFamily, ExamId, MarkingScheme, QuestionType, TimingMode } from './exam';
import type { NumericAnswer, QuestionFigure, QuestionOption, QuestionStatus } from './question';
import type { Coupon, SeriesKind, SeriesStatus, TestSeries } from './series';
import type { Batch, Student, StudentStatus } from './student';
import type { ReviewStatus, TestListStatus, TestRules, TestStatus } from './test';
import type { TeacherSubject } from './staff';

// ------------------------------------------------------------------ Taxonomy

export interface TaxonomySubject {
  name: string;
  topics: string[];
}

/** The exams, their subjects and the topics under each subject. Filters and the question editor read this. */
export interface TaxonomyExam {
  exam: ExamFamily;
  subjects: TaxonomySubject[];
}

// ------------------------------------------------------------------ Question bank

/** One row of the question bank table. The full question is loaded when it is opened. */
export interface QuestionListItem {
  id: Id;
  /** The question text without formatting, cut to a line. */
  stemPreview: string;
  exam: ExamFamily;
  subject: string;
  topic: string;
  type: QuestionType;
  difficulty: Difficulty;
  marking: MarkingScheme;
  usedInTests: number;
  updatedAt: IsoDate;
  status: QuestionStatus;
}

export interface QuestionQuery extends PageQuery {
  exam?: ExamFamily;
  subject?: string;
  topic?: string;
  type?: QuestionType;
  difficulty?: Difficulty;
  status?: QuestionStatus;
}

export interface QuestionBankCounts {
  total: number;
  published: number;
  draft: number;
  inReview: number;
  archived: number;
}

export interface QuestionBankPage extends Paged<QuestionListItem> {
  /** Counts for the whole bank, not just the filtered rows. */
  counts: QuestionBankCounts;
}

export type BulkQuestionAction = 'archive' | 'duplicate' | 'change-topic';

export interface BulkQuestionRequest {
  ids: Id[];
  action: BulkQuestionAction;
  /** For "change-topic". */
  subject?: string;
  topic?: string;
}

export interface BulkQuestionResult {
  affected: number;
}

export interface PassageDraft {
  title: string;
  body: RichText;
}

/** A question being written. It is the same shape for a new question and for an edit. */
export interface QuestionInput {
  exam: ExamFamily;
  subject: string;
  topic: string;
  type: QuestionType;
  difficulty: Difficulty;
  stem: RichText;
  /** Four options for single, multiple and passage questions. Empty for numerical. */
  options: QuestionOption[];
  correctKeys: string[];
  numericAnswer?: NumericAnswer;
  solution: RichText;
  marking: MarkingScheme;
  figure?: QuestionFigure;
  /** Only for passage-based questions. */
  passage?: PassageDraft;
}

export interface SaveQuestionRequest {
  question: QuestionInput;
  /** "draft" keeps it private to teachers. "published" lets tests use it. */
  status: 'draft' | 'published';
}

/** A question as loaded for editing. */
export interface QuestionDetail extends QuestionInput {
  id: Id;
  status: QuestionStatus;
  usedInTests: number;
  updatedAt: IsoDate;
  createdBy: string;
}

// ------------------------------------------------------------------ Excel import

export type ImportKind = 'questions' | 'students';

export interface ImportRowError {
  /** The row number in the sheet, counting the header as row 1. */
  row: number;
  column: string;
  message: string;
  fix: string;
}

/** What the server found in an uploaded sheet, before anything is saved. */
export interface ImportPreview {
  importId: Id;
  kind: ImportKind;
  fileName: string;
  sheetName: string;
  sizeBytes: number;
  totalRows: number;
  validRows: number;
  errorRows: number;
  duplicateRows: number;
  errors: ImportRowError[];
}

export interface ImportResult {
  imported: number;
  skipped: number;
}

// ------------------------------------------------------------------ Tests

export interface AdminTestRow {
  id: Id;
  name: string;
  seriesId: Id;
  seriesName: string;
  exam: ExamId;
  status: TestStatus;
  /** Null while a draft has no date yet. */
  opensAt: IsoDateTime | null;
  durationMinutes: number;
  /** How many questions the pattern asks for. */
  totalQuestions: number;
  /** How many are in the test now. */
  addedQuestions: number;
  registered: number;
  updatedBy: string;
  reviewStatus: ReviewStatus;
}

export interface TestListQuery extends PageQuery {
  status?: TestListStatus;
  seriesId?: Id;
}

export interface BuilderSection {
  id: Id;
  name: string;
  /** The subject the questions come from. */
  subject: string;
  /** How many questions the section needs. */
  questionCount: number;
  durationMinutes?: number;
  questionIds: Id[];
}

/** A test as the builder edits it. */
export interface TestDraft {
  name: string;
  seriesId: Id;
  exam: ExamId;
  /** Local date and time of opening, or null before one is chosen. */
  opensAt: IsoDateTime | null;
  durationMinutes: number;
  languages: ('en' | 'hi')[];
  timingMode: TimingMode;
  sections: BuilderSection[];
  rules: TestRules;
}

export interface TestDetail extends TestDraft {
  id: Id;
  status: TestStatus;
  registered: number;
  /** Marks for the whole test, taken from the exam pattern. */
  totalMarks: number;
  /** The questions in the sections, so the builder can show them without more calls. */
  questions: QuestionListItem[];
  /** The marks for one question of each type, taken from the exam pattern. */
  marking: Partial<Record<QuestionType, MarkingScheme>>;
  /** The last moment a student may start. Left out when the test stays open. */
  closesAt?: IsoDateTime;
  reviewStatus: ReviewStatus;
  /** What an admin asked to change. */
  reviewNote?: string;
  /** Who approved it or sent it back. Empty when nobody has. */
  reviewedBy: string;
  /** When it was last sent for checking. An approval names it, so nobody approves a version they have not read. */
  submittedAt?: IsoDateTime | null;
  /** False for a teacher of another subject. */
  canEdit: boolean;
}

/** What the signed-in person may make tests of. */
export interface MyTestSubjects {
  /** True for an admin and the super admin. */
  all: boolean;
  /** A teacher's own subjects. Empty until an admin chooses them. */
  subjects: TeacherSubject[];
}

export interface SaveTestRequest {
  test: TestDraft;
}

/** Times only: a test goes live exactly as it was approved. */
export interface PublishTestRequest {
  /** Left out: it opens now. */
  opensAt?: IsoDateTime;
  /** Left out: it stays open. */
  closesAt?: IsoDateTime;
}

export interface AddQuestionsToTestRequest {
  questionIds: Id[];
}

export interface AddQuestionsToTestResult {
  added: number;
  /** Not added because the test already has them. */
  alreadyInTest: number;
  /** Not added because no section of the test takes that subject. */
  noMatchingSection: number;
  /** Not added because the section that takes them already has every question it needs. */
  sectionFull: number;
  /** Not added because only published questions can go into a test. */
  notPublished: number;
}

// ------------------------------------------------------------------ Series, pricing and coupons

/** A series in the admin list. The same shape as the public one, with its coupons. */
export interface AdminSeries extends TestSeries {
  coupons: Coupon[];
}

/** A series as offered in a drop-down: teachers use it too, so it carries no money. */
export interface SeriesOption {
  id: Id;
  name: string;
  exam: ExamId;
  kind: SeriesKind;
}

export interface AdminSeriesSummary {
  seriesCount: number;
  enrolments: number;
  /** Rupees taken in this year. */
  earnedThisYear: number;
}

export interface AdminSeriesList {
  items: AdminSeries[];
  summary: AdminSeriesSummary;
}

export interface UpdatePricingRequest {
  price: number;
  mrp: number;
  validityMonths: number;
  freeTestCount: number;
}

export interface UpdateSeriesRequest {
  name: string;
  tagline: string;
  status: SeriesStatus;
}

export interface CreateSeriesRequest {
  name: string;
  exam: ExamId;
  /** The price, MRP and validity of previous-year papers are ignored: they are free. */
  kind: SeriesKind;
  price: number;
  mrp: number;
  validityMonths: number;
}

export interface CreateCouponRequest {
  code: string;
  kind: 'percent' | 'amount';
  value: number;
  endsOn?: IsoDate;
}

// ------------------------------------------------------------------ Students and batches

export interface StudentQuery extends PageQuery {
  batchId?: Id;
  seriesId?: Id;
  city?: string;
  status?: StudentStatus;
}

export interface StudentPage extends Paged<Student> {
  /** Everyone in the institute, and how many were active in the last seven days. */
  totals: { students: number; activeLast7Days: number };
  cities: string[];
}

export interface AddStudentRequest {
  name: string;
  /** The Gmail address the student will sign in with. */
  email: string;
  phone?: string;
  city?: string;
  /** Null for a student who is not in a batch and only takes tests online. */
  batchId: Id | null;
  seriesIds: Id[];
}

export interface BatchStudent {
  id: Id;
  name: string;
  joinedOn: IsoDate;
}

export interface BatchDetail extends Batch {
  series: { id: Id; name: string }[];
  recentStudents: BatchStudent[];
}

export interface BatchList {
  items: Batch[];
  totalStudents: number;
}

export interface CreateBatchRequest {
  name: string;
  exam: ExamFamily;
  schedule: string;
  startsOn: IsoDate;
  teacherName: string;
  seats: number;
  feePerStudent: number;
  seriesIds: Id[];
}

export interface AddStudentsToBatchRequest {
  /** Gmail addresses, one for each student to add. */
  emails: string[];
}

export interface AddStudentsToBatchResult {
  added: number;
  /** Emails that are not on the student list. Add them as students first. */
  notFound: string[];
  /** Emails that were already in this batch. */
  alreadyInBatch: string[];
}

// ------------------------------------------------------------------ Dashboard and analytics

export type AttentionKind = 'import-errors' | 'reported-questions' | 'test-incomplete' | 'draft-tests';

export interface AttentionItem {
  id: Id;
  kind: AttentionKind;
  /** The number the sentence is about: failed rows, reports, missing questions or draft tests. */
  count: number;
  /** A test name or a person's name, when the sentence needs one. */
  subject?: string;
  /** The section that is short of questions, for "test-incomplete". */
  section?: string;
  /** When the test opens, for "test-incomplete". */
  opensAt?: IsoDateTime;
  /** The page that fixes it. */
  to: string;
}

export interface AttemptsPerDay {
  date: IsoDate;
  attempts: number;
}

export interface AdminDashboardData {
  activeStudents: number;
  joinedThisMonth: number;
  testsThisWeek: number;
  liveNow: number;
  scheduled: number;
  /** 0 to 100. */
  attemptRate: number;
  /** Percentage points against last week. */
  attemptRateChange: number;
  revenueThisMonth: number;
  newEnrolments: number;
  upcomingTests: AdminTestRow[];
  attention: AttentionItem[];
  attemptsPerDay: AttemptsPerDay[];
}

export interface ScoreBucket {
  from: number;
  to: number;
  count: number;
}

export interface SubjectAverage {
  name: string;
  average: number;
  max: number;
}

export interface HardQuestion {
  questionId: Id;
  /** Position in the paper. */
  number: number;
  stemShort: string;
  subject: string;
  topic: string;
  /** 0 to 100. */
  correctPercent: number;
  averageTimeSeconds: number;
}

export interface TestAnalytics {
  testId: Id;
  testName: string;
  heldOn: IsoDate;
  registered: number;
  attempted: number;
  totalMarks: number;
  averageScore: number;
  medianScore: number;
  highestScore: number;
  topperName: string;
  topperCity: string;
  medianTimeSeconds: number;
  durationMinutes: number;
  distribution: ScoreBucket[];
  subjectAverages: SubjectAverage[];
  hardest: HardQuestion[];
}

export interface AnalyticsQuery {
  testId: Id;
  /** Leave out for every batch. */
  batchId?: Id;
}
