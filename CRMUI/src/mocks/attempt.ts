import { STORAGE_KEYS } from '@/config/constants';
import { readJson, writeJson } from '@/lib/storage';
import type {
  AttemptAnswer,
  AttemptQuestion,
  AttemptSession,
  PaletteStatus,
  Question,
  QuestionLanguage,
  SaveAnswersRequest,
  StudentTest,
  SubmitAttemptRequest,
  SubmitAttemptResponse,
  SubmitReason,
  TestBrief,
} from '@/types';
import { ApiError } from '@/api/errors';
import { estimatePercentile, gradeAnswers, PARTIAL_PER_OPTION } from './grading';
import { paperFor, type Paper } from './papers';
import { localize } from './papers/language';
import { PREVIOUS_YEAR_SERIES_ID, studentTests } from './student';

interface StoredAttempt {
  id: string;
  testId: string;
  language: QuestionLanguage;
  startedAt: string;
  deadlineAt: string;
  submittedAt?: string;
  submitReason?: SubmitReason;
  /** Only the questions the student has touched. The rest are "not visited". */
  answers: Record<string, AttemptAnswer>;
  tabSwitchCount: number;
  /** Started from a browser that nobody had signed in to. */
  guest?: boolean;
  score?: number;
  percentile?: number;
}

const MINUTE = 60_000;
/** The server still accepts a save this long after the deadline, to cover a slow network. */
const SAVE_GRACE_MS = 2 * MINUTE;
/** Chapter test 05 is already half done when the demo opens. */
const SEEDED_ATTEMPT_ID = 'att-ch-05';

/** The real number is in the database: fn_guest_paper_limit(). */
export const GUEST_LIMIT = 5;

let store: Record<string, StoredAttempt> | null = null;

function seed(attempts: Record<string, StoredAttempt>): void {
  if (attempts[SEEDED_ATTEMPT_ID]) return;
  const test = studentTests.find((candidate) => candidate.attemptId === SEEDED_ATTEMPT_ID);
  const paper = test ? paperFor(test.id) : undefined;
  if (!test || !paper || test.status !== 'in-progress') return;

  const startedMs = Date.now() - 21 * MINUTE;
  const answers: Record<string, AttemptAnswer> = {};
  paper.questions.slice(0, 22).forEach((question, index) => {
    const answered = index < 18;
    const marked = index === 4 || index === 11 || index === 20;
    const status: PaletteStatus = answered ? (marked ? 'answered-marked' : 'answered') : marked ? 'marked' : 'not-answered';
    answers[question.id] = {
      questionId: question.id,
      selectedKeys: answered && question.type !== 'numerical' ? seededKeys(question, index) : [],
      numericText: answered && question.type === 'numerical' ? String(question.numericAnswer?.value ?? 0) : '',
      status,
      timeSpentSeconds: 30 + ((index * 7) % 50),
    };
  });

  attempts[SEEDED_ATTEMPT_ID] = {
    id: SEEDED_ATTEMPT_ID,
    testId: test.id,
    language: 'en',
    startedAt: new Date(startedMs).toISOString(),
    deadlineAt: new Date(startedMs + test.durationMinutes * MINUTE).toISOString(),
    answers,
    tabSwitchCount: 0,
  };
}

function seededKeys(question: Question, index: number): string[] {
  if (question.type === 'multiple') return ['A', 'C'];
  return [['A', 'B', 'C', 'D'][index % 4] ?? 'A'];
}

function attempts(): Record<string, StoredAttempt> {
  if (!store) {
    store = readJson<Record<string, StoredAttempt>>(STORAGE_KEYS.mockAttempts, {});
    seed(store);
    persist();
  }
  return store;
}

function persist(): void {
  if (store) writeJson(STORAGE_KEYS.mockAttempts, store);
}

function openedEarly(): string[] {
  return readJson<string[]>(STORAGE_KEYS.mockOpenedTests, []);
}

function testOrThrow(testId: string): StudentTest {
  const test = studentTests.find((candidate) => candidate.id === testId);
  if (!test) throw new ApiError(404, { code: 'TEST_NOT_FOUND', message: 'We could not find that test.' });
  return test;
}

function paperOrThrow(testId: string): Paper {
  const paper = paperFor(testId);
  if (!paper) throw new ApiError(404, { code: 'PAPER_NOT_IN_DEMO', message: 'The demo has no questions for this test yet.' });
  return paper;
}

function attemptOrThrow(attemptId: string): StoredAttempt {
  const found = attempts()[attemptId];
  if (!found) throw new ApiError(404, { code: 'ATTEMPT_NOT_FOUND', message: 'We could not find that attempt.' });
  return found;
}

function isOpen(test: StudentTest): boolean {
  return test.status === 'live' || test.status === 'in-progress' || Date.parse(test.opensAt) <= Date.now() || openedEarly().includes(test.id);
}

/** How many different papers were started here without signing in. */
export function guestPapersUsed(): number {
  return new Set(Object.values(attempts()).filter((attempt) => attempt.guest).map((attempt) => attempt.testId)).size;
}

function maxMarks(paper: Paper): number {
  return paper.questions.reduce((sum, question) => sum + question.marking.correct, 0);
}

/** Makes the test lists match the attempts: a started test shows "Resume", a submitted one shows its score. */
export function syncTestStatuses(): void {
  for (const attempt of Object.values(attempts())) {
    const test = studentTests.find((candidate) => candidate.id === attempt.testId);
    if (!test) continue;
    if (attempt.submittedAt) {
      Object.assign(test, { status: 'completed', attemptId: attempt.id, score: attempt.score, percentile: attempt.percentile });
    } else {
      Object.assign(test, { status: 'in-progress', attemptId: attempt.id });
    }
  }
}

export function briefFor(testId: string, guest: boolean): TestBrief {
  const test = testOrThrow(testId);
  const paper = paperOrThrow(testId);
  const own = Object.values(attempts()).find((attempt) => attempt.testId === testId);
  const full = test.kind === 'full';

  return {
    testId,
    name: test.name,
    seriesLabel: test.seriesLabel,
    opensAt: test.opensAt,
    durationMinutes: test.durationMinutes,
    totalQuestions: paper.questions.length,
    totalMarks: maxMarks(paper),
    timingMode: 'overall',
    sections: paper.sections.map((section) => ({ id: section.id, name: section.name, questionCount: section.questionIds.length })),
    marking: paper.marking,
    warnOnTabSwitch: true,
    tabSwitchLimit: full ? 5 : 0,
    languages: paper.languages,
    canStart: isOpen(test) && !(guest && test.seriesId !== PREVIOUS_YEAR_SERIES_ID),
    reason: guest && test.seriesId !== PREVIOUS_YEAR_SERIES_ID ? 'not_entitled' : isOpen(test) ? 'ok' : 'not_open_yet',
    attemptId: own?.id ?? test.attemptId,
    finished: own?.submittedAt !== undefined || test.status === 'completed',
  };
}

/** Demo only: opens a test that is not open yet so the whole flow can be tried. There is no such endpoint in the real API. */
export function openEarly(testId: string): void {
  testOrThrow(testId);
  paperOrThrow(testId);
  const list = openedEarly();
  if (!list.includes(testId)) writeJson(STORAGE_KEYS.mockOpenedTests, [...list, testId]);
}

export function startAttemptFor(testId: string, language: QuestionLanguage, guest: boolean): string {
  const test = testOrThrow(testId);
  paperOrThrow(testId);

  const running = Object.values(attempts()).find((attempt) => attempt.testId === testId && !attempt.submittedAt);
  if (running) return running.id;
  if (Object.values(attempts()).some((attempt) => attempt.testId === testId && attempt.submittedAt) || test.status === 'completed') {
    throw new ApiError(409, { code: 'ALREADY_SUBMITTED', message: 'You have already taken this test.' });
  }
  if (!isOpen(test)) throw new ApiError(403, { code: 'NOT_OPEN', message: 'This test has not opened yet.' });

  if (guest && test.seriesId !== PREVIOUS_YEAR_SERIES_ID) throw new ApiError(403, { code: 'GUEST_NOT_ALLOWED', message: 'Sign in with Google to take this test.' });
  if (guest && guestPapersUsed() >= GUEST_LIMIT) {
    throw new ApiError(403, { code: 'GUEST_LIMIT_REACHED', message: 'You have used all your free papers. Sign in with Google to go on. It is free.' });
  }

  const now = Date.now();
  const id = `att-${testId}-${now.toString(36)}`;
  attempts()[id] = {
    id,
    testId,
    language,
    startedAt: new Date(now).toISOString(),
    deadlineAt: new Date(now + test.durationMinutes * MINUTE).toISOString(),
    answers: {},
    tabSwitchCount: 0,
    ...(guest ? { guest } : {}),
  };
  persist();
  syncTestStatuses();
  return id;
}

function toAttemptQuestion(question: Question, number: number, sectionId: string, language: QuestionLanguage): AttemptQuestion {
  const text = localize(question, language);
  return {
    id: question.id,
    number,
    sectionId,
    type: question.type,
    stem: text.stem,
    options: text.options,
    marking: { ...question.marking, partialPerOption: question.type === 'multiple' ? PARTIAL_PER_OPTION : undefined },
    passageId: question.passageId,
    figure: question.figure,
    language: text.language,
  };
}

export function sessionFor(attemptId: string): AttemptSession {
  let attempt = attemptOrThrow(attemptId);

  if (!attempt.submittedAt && Date.now() > Date.parse(attempt.deadlineAt)) {
    finish(attempt, undefined, 'timeout');
    attempt = attemptOrThrow(attemptId);
  }
  if (attempt.submittedAt) {
    throw new ApiError(409, { code: 'ATTEMPT_SUBMITTED', message: 'This test has already been submitted.' });
  }

  const test = testOrThrow(attempt.testId);
  const paper = paperOrThrow(attempt.testId);
  const sectionOf = new Map(paper.sections.flatMap((section) => section.questionIds.map((id) => [id, section.id] as const)));

  return {
    attemptId: attempt.id,
    testId: attempt.testId,
    testName: test.name,
    seriesLabel: test.seriesLabel,
    startedAt: attempt.startedAt,
    deadlineAt: attempt.deadlineAt,
    serverNow: new Date().toISOString(),
    durationMinutes: test.durationMinutes,
    language: attempt.language,
    sections: paper.sections.map((section) => ({ id: section.id, name: section.name, questionIds: section.questionIds })),
    questions: paper.questions.map((question, index) => toAttemptQuestion(question, index + 1, sectionOf.get(question.id) ?? '', attempt.language)),
    passages: paper.passages,
    answers: Object.values(attempt.answers),
    tabSwitchCount: attempt.tabSwitchCount,
    warnOnTabSwitch: true,
    tabSwitchLimit: test.kind === 'full' ? 5 : 0,
  };
}

export function saveFor(attemptId: string, request: SaveAnswersRequest): string {
  const attempt = attemptOrThrow(attemptId);
  if (attempt.submittedAt) throw new ApiError(409, { code: 'ATTEMPT_SUBMITTED', message: 'This test has already been submitted.' });
  if (Date.now() > Date.parse(attempt.deadlineAt) + SAVE_GRACE_MS) {
    throw new ApiError(409, { code: 'ATTEMPT_ENDED', message: 'The time for this test is over.' });
  }
  for (const answer of request.answers) attempt.answers[answer.questionId] = answer;
  attempt.tabSwitchCount = Math.max(attempt.tabSwitchCount, request.tabSwitchCount);
  persist();
  return new Date().toISOString();
}

function finish(attempt: StoredAttempt, request: SubmitAttemptRequest | undefined, reason: SubmitReason): void {
  if (attempt.submittedAt) return;
  const paper = paperOrThrow(attempt.testId);
  if (request) {
    attempt.answers = Object.fromEntries(request.answers.map((answer) => [answer.questionId, answer]));
    attempt.tabSwitchCount = Math.max(attempt.tabSwitchCount, request.tabSwitchCount);
  }
  const grade = gradeAnswers(paper, Object.values(attempt.answers));
  attempt.submittedAt = new Date().toISOString();
  attempt.submitReason = reason;
  attempt.score = grade.score;
  attempt.percentile = estimatePercentile(grade.score, grade.maxScore);
  persist();
  syncTestStatuses();
}

export function submitFor(attemptId: string, request: SubmitAttemptRequest): SubmitAttemptResponse {
  const attempt = attemptOrThrow(attemptId);
  finish(attempt, request, request.reason);
  return { attemptId, submittedAt: attempt.submittedAt ?? new Date().toISOString() };
}

/** For the "Continue where you left off" card on the home screen. */
export function progressOf(attemptId: string): { answered: number; totalQuestions: number; minutesLeft: number } | undefined {
  const attempt = attempts()[attemptId];
  if (!attempt || attempt.submittedAt) return undefined;
  const paper = paperFor(attempt.testId);
  if (!paper) return undefined;
  const answered = Object.values(attempt.answers).filter((answer) => answer.status === 'answered' || answer.status === 'answered-marked').length;
  return {
    answered,
    totalQuestions: paper.questions.length,
    minutesLeft: Math.max(0, Math.ceil((Date.parse(attempt.deadlineAt) - Date.now()) / MINUTE)),
  };
}

/** One stored attempt, for the result screen. An attempt whose time ran out while the student was away is ended here, as the server would. */
export function findAttempt(attemptId: string): StoredAttempt | undefined {
  const found = attempts()[attemptId];
  if (found && !found.submittedAt && Date.now() > Date.parse(found.deadlineAt)) finish(found, undefined, 'timeout');
  return found;
}

export type { StoredAttempt };
