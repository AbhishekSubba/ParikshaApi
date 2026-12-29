import type { Id, IsoDateTime, RichText } from './common';
import type { Difficulty, QuestionType } from './exam';
import type { AttemptMarking, SubmitReason } from './attempt';
import type { NumericAnswer, Passage, QuestionFigure, QuestionOption } from './question';
import type { QuestionLanguage } from './student';

/** How one question went. "partial" is a multiple-correct question that was only partly right. */
export type QuestionOutcome = 'correct' | 'partial' | 'wrong' | 'skipped';

export interface ResultSection {
  id: Id;
  name: string;
  score: number;
  maxScore: number;
  /** The average score of every student who took this test, in the same section. */
  batchAverage: number;
  correct: number;
  partial: number;
  wrong: number;
  skipped: number;
  timeSeconds: number;
}

export interface ResultTopic {
  subject: string;
  topic: string;
  correct: number;
  /** Every question on this topic in the test, answered or not. */
  total: number;
  /** Percentage 0 to 100: correct out of total. */
  accuracy: number;
}

/** One question as the student sees it in the review: their answer, the right answer and the solution. */
export interface ReviewQuestion {
  id: Id;
  number: number;
  sectionId: Id;
  subject: string;
  topic: string;
  type: QuestionType;
  difficulty: Difficulty;
  marking: AttemptMarking;
  stem: RichText;
  options: QuestionOption[];
  passageId?: Id;
  figure?: QuestionFigure;
  /** The language the stem, options and solution are in. English when there was no translation. */
  language: QuestionLanguage;
  correctKeys: string[];
  numericAnswer?: NumericAnswer;
  solution: RichText;
  /** What the student chose. Empty when nothing was chosen. */
  yourKeys: string[];
  yourNumeric: string;
  outcome: QuestionOutcome;
  /** Marks this question gave: positive, negative or zero. */
  marks: number;
  timeSeconds: number;
  /** Set when the student has saved this question. */
  bookmarkId?: Id;
}

export interface ResultReport {
  attemptId: Id;
  testId: Id;
  testName: string;
  seriesId: Id;
  seriesLabel: string;
  /** For the "back" link, for example "JEE Main 2027 Test Series". */
  seriesName: string;
  startedAt: IsoDateTime;
  submittedAt: IsoDateTime;
  /** Why the test ended. Anything but "student" was done by the system. */
  submitReason: SubmitReason;
  tabSwitchCount: number;
  durationMinutes: number;
  timeTakenSeconds: number;

  score: number;
  maxScore: number;
  /** Marks added by right answers, and marks taken off by wrong ones (a positive number). Gained minus lost is the score. */
  marksGained: number;
  marksLost: number;
  rank: number;
  totalStudents: number;
  percentile: number;
  /** Percentage 0 to 100: right answers out of questions attempted. */
  accuracy: number;
  totalQuestions: number;
  attempted: number;
  correct: number;
  partial: number;
  wrong: number;
  skipped: number;

  sections: ResultSection[];
  strongTopics: ResultTopic[];
  weakTopics: ResultTopic[];
  questions: ReviewQuestion[];
  passages: Passage[];
}

export type ReportIssueCategory = 'wrong-key' | 'wrong-solution' | 'unclear' | 'typo' | 'other';

export interface ReportIssueRequest {
  category: ReportIssueCategory;
  note: string;
}

export interface AddBookmarkRequest {
  attemptId: Id;
  questionId: Id;
}
