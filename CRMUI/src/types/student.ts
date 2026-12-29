import type { Id, IsoDate, IsoDateTime } from './common';
import type { ExamFamily } from './exam';
import type { SeriesTestKind } from './series';

export type StudentStatus = 'active' | 'invited' | 'inactive';

export interface Student {
  id: Id;
  name: string;
  email: string;
  phone: string;
  city: string;
  batchId: Id | null;
  batchName: string | null;
  seriesNames: string[];
  testsTaken: number;
  /** Null until the first test is taken. */
  avgPercentile: number | null;
  lastActiveAt: IsoDateTime | null;
  status: StudentStatus;
}

export interface Batch {
  id: Id;
  name: string;
  exam: ExamFamily;
  schedule: string;
  teacherName: string;
  seatsFilled: number;
  seats: number;
  feePerStudent: number;
  startsOn: IsoDate;
  avgAttendance: number;
  avgPercentile: number;
}

export type LeaderboardScope = 'all-india' | 'my-batch' | 'my-city';

export interface LeaderboardEntry {
  rank: number;
  /** Initials only when the student has not opted in to showing their name. */
  displayName: string;
  city: string;
  score: number;
  isYou: boolean;
}

export interface Bookmark {
  id: Id;
  questionId: Id;
  subject: string;
  topic: string;
  stemPreview: string;
  /** For example "Full Test 07 · Q14". */
  source: string;
  outcome: 'correct' | 'wrong' | 'skipped';
  /** Plain text. The full rich solution with maths comes with the result screens. */
  correctAnswer: string;
  solution: string;
}

export type PaymentStatus = 'paid' | 'failed' | 'refunded' | 'pending';

export interface Payment {
  id: Id;
  title: string;
  amount: number;
  status: PaymentStatus;
  method: string;
  paidAt: IsoDate;
  note?: string;
  /** Lets "Try again" open the series that failed to sell. */
  seriesSlug?: string;
}

/** A test series the student has bought. */
export interface EnrolledSeries {
  id: Id;
  name: string;
  completedTests: number;
  totalTests: number;
  validTill: IsoDate;
  avgPercentile: number | null;
  /** The next test to take. Null when every test is done. */
  next: { name: string; status: StudentTestStatus; opensAt: IsoDateTime } | null;
}

/**
 * upcoming     not open yet, instructions can be read
 * live         open now, not started
 * in-progress  started and not submitted
 * completed    submitted
 */
export type StudentTestStatus = 'upcoming' | 'live' | 'in-progress' | 'completed';

export interface StudentTest {
  id: Id;
  seriesId: Id;
  /** Short series name shown before the test name, for example "JEE Main 2027". */
  seriesLabel: string;
  name: string;
  kind: SeriesTestKind;
  status: StudentTestStatus;
  opensAt: IsoDateTime;
  durationMinutes: number;
  totalMarks: number;
  /** Set when the student has started or finished the test. */
  attemptId?: Id;
  score?: number;
  percentile?: number;
}

export interface DashboardResume {
  attemptId: Id;
  testId: Id;
  testName: string;
  answered: number;
  totalQuestions: number;
  minutesLeft: number;
}

export interface PercentilePoint {
  /** For example "T7". */
  label: string;
  value: number;
}

export interface StudentDashboard {
  nextTest: StudentTest | null;
  resume: DashboardResume | null;
  stats: { testsTaken: number; avgPercentile: number | null; dayStreak: number };
  percentileTrend: PercentilePoint[];
  /** Last point minus the one before it. Null with fewer than two points. */
  percentileChange: number | null;
  series: EnrolledSeries[];
}

export interface LeaderboardView {
  testId: Id;
  testName: string;
  scope: LeaderboardScope;
  totalStudents: number;
  you: { rank: number; score: number; maxScore: number; percentile: number };
  top: LeaderboardEntry[];
  near: LeaderboardEntry[];
}

export type QuestionLanguage = 'en' | 'hi';

export interface StudentPreferences {
  questionLanguage: QuestionLanguage;
  whatsappReminders: boolean;
  showNameOnLeaderboard: boolean;
  weeklyEmail: boolean;
}

export interface StudentProfile {
  id: Id;
  name: string;
  email: string;
  phone: string;
  city: string;
  batchName: string | null;
  preferences: StudentPreferences;
}
