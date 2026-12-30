import type { Id, IsoDateTime } from './common';
import type { ExamId, TimingMode } from './exam';

export type TestStatus = 'draft' | 'scheduled' | 'live' | 'ended';

/** Where a test stands in the checking. Only an approved test can go live. */
export type ReviewStatus = 'draft' | 'submitted' | 'changes-requested' | 'approved';

/** What the tests list can be filtered by: a status, or a draft that waits for an admin or may go live. */
export type TestListStatus = TestStatus | 'to-check' | 'approved';

export interface TestSection {
  id: Id;
  name: string;
  questionIds: Id[];
  /** How many questions this section needs. */
  questionCount: number;
  marks: number;
  /** Required when the test timing mode is "sectional". */
  durationMinutes?: number;
}

export interface TestRules {
  shuffleQuestions: boolean;
  shuffleOptions: boolean;
  /** Warn the student when they leave the test page. */
  warnOnTabSwitch: boolean;
  /** After this many warnings the test submits itself. 0 means never. */
  tabSwitchLimit: number;
  showAnswersAfterTest: boolean;
  allowPause: boolean;
}

export interface Test {
  id: Id;
  seriesId: Id;
  name: string;
  exam: ExamId;
  status: TestStatus;
  opensAt: IsoDateTime;
  /** The window ends this long after it opens. Students can still start until then. */
  durationMinutes: number;
  totalQuestions: number;
  totalMarks: number;
  timingMode: TimingMode;
  sections: TestSection[];
  rules: TestRules;
  registered: number;
  languages: ('en' | 'hi')[];
}
