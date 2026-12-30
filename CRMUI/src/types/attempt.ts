import type { Id, IsoDateTime, RichText } from './common';
import type { MarkingScheme, QuestionType, TimingMode } from './exam';
import type { Passage, QuestionFigure, QuestionOption } from './question';
import type { QuestionLanguage } from './student';

/** The five states a question can be in. Shown by shape, colour and a label, never by colour alone. */
export type PaletteStatus = 'not-visited' | 'not-answered' | 'answered' | 'marked' | 'answered-marked';

export interface AttemptAnswer {
  questionId: Id;
  /** Selected option keys. Empty when nothing is selected. */
  selectedKeys: string[];
  /** For numerical questions. Kept as text so "0.5" and "0.50" are not rewritten while typing. */
  numericText: string;
  status: PaletteStatus;
  timeSpentSeconds: number;
}

export interface Attempt {
  id: Id;
  testId: Id;
  studentId: Id;
  startedAt: IsoDateTime;
  /** The server decides when the test ends. The browser clock is never trusted. */
  deadlineAt: IsoDateTime;
  submittedAt?: IsoDateTime;
  answers: AttemptAnswer[];
  tabSwitchCount: number;
}

// ---------------------------------------------------------------- Before the test

/** One line of "Marking and timing" on the instructions screen. */
export interface MarkingLine {
  type: QuestionType;
  correct: number;
  wrong: number;
  /** Marks for each correct option when only some of the right options are chosen. Multiple-correct only. */
  partialPerOption?: number;
}

export interface TestBriefSection {
  id: Id;
  name: string;
  questionCount: number;
}

/** Everything the instructions screen shows. The same text the student will be held to. */
export interface TestBrief {
  testId: Id;
  name: string;
  seriesLabel: string;
  opensAt: IsoDateTime;
  durationMinutes: number;
  totalQuestions: number;
  totalMarks: number;
  timingMode: TimingMode;
  sections: TestBriefSection[];
  marking: MarkingLine[];
  warnOnTabSwitch: boolean;
  /** After this many warnings the test submits itself. 0 means never. */
  tabSwitchLimit: number;
  languages: QuestionLanguage[];
  canStart: boolean;
  /** Why it cannot be started: not_open_yet, closed, not_entitled, limit_reached or no_questions. "ok" when it can. */
  reason: string;
  /** The running attempt (to resume) or the finished one (to see the result). */
  attemptId?: Id;
  finished: boolean;
}

// ---------------------------------------------------------------- During the test

export type AttemptFigure = QuestionFigure;

export interface AttemptMarking extends MarkingScheme {
  partialPerOption?: number;
}

/** A question as the student sees it. The right answer is never sent to the browser. */
export interface AttemptQuestion {
  id: Id;
  /** Position in the whole test, starting at 1. */
  number: number;
  sectionId: Id;
  type: QuestionType;
  stem: RichText;
  options: QuestionOption[];
  marking: AttemptMarking;
  passageId?: Id;
  figure?: AttemptFigure;
  /** The language this text is in. It can differ from the language asked for when no translation exists. */
  language: QuestionLanguage;
}

export interface AttemptSectionInfo {
  id: Id;
  name: string;
  questionIds: Id[];
}

export interface AttemptSession {
  attemptId: Id;
  testId: Id;
  testName: string;
  seriesLabel: string;
  startedAt: IsoDateTime;
  /** When the server will end the test. */
  deadlineAt: IsoDateTime;
  /** The server clock at the moment of this response. Used to correct the phone's clock. */
  serverNow: IsoDateTime;
  durationMinutes: number;
  language: QuestionLanguage;
  sections: AttemptSectionInfo[];
  questions: AttemptQuestion[];
  passages: Passage[];
  /** What the server has saved so far. */
  answers: AttemptAnswer[];
  tabSwitchCount: number;
  warnOnTabSwitch: boolean;
  tabSwitchLimit: number;
}

export interface StartAttemptRequest {
  language: QuestionLanguage;
}

export interface StartAttemptResponse {
  attemptId: Id;
}

export interface SaveAnswersRequest {
  /** Only the answers that changed since the last save. */
  answers: AttemptAnswer[];
  tabSwitchCount: number;
}

export interface SaveAnswersResponse {
  savedAt: IsoDateTime;
}

/** Why the test was submitted. The institute sees this in the student's record. */
export type SubmitReason = 'student' | 'timeout' | 'tab-limit';

export interface SubmitAttemptRequest {
  /** Every answer, so the result is right even if an earlier save was lost. */
  answers: AttemptAnswer[];
  tabSwitchCount: number;
  reason: SubmitReason;
}

export interface SubmitAttemptResponse {
  attemptId: Id;
  submittedAt: IsoDateTime;
}
