import { cleanNumericInput, parseNumeric } from '@/lib/numeric';
import type { AttemptAnswer, AttemptQuestion, Id, PaletteStatus, QuestionType } from '@/types';

/**
 * Everything that changes while a student takes a test, in one place.
 * The reducer is plain data in and plain data out, so it can be tested without a browser.
 *
 * Every question has an answer entry from the start. "Not visited" is its status, so the palette
 * and the submit summary read from one list.
 */
export interface AttemptState {
  order: readonly Id[];
  types: Readonly<Record<Id, QuestionType>>;
  currentIndex: number;
  answers: Record<Id, AttemptAnswer>;
  /** Question id to the change number it had when it last changed. An answer is dirty until the server has that change. */
  dirty: Record<Id, number>;
  /** Goes up by one on every change. */
  version: number;
  /** When the student arrived on the current question, in milliseconds. Used to count time spent. */
  enteredAtMs: number;
}

export type AttemptAction =
  | { type: 'goto'; index: number; nowMs: number }
  | { type: 'select'; questionId: Id; key: string }
  | { type: 'setNumeric'; questionId: Id; text: string }
  | { type: 'clear'; questionId: Id }
  | { type: 'setMarked'; questionId: Id; marked: boolean }
  | { type: 'synced'; versions: Record<Id, number> };

export function hasResponse(answer: AttemptAnswer, type: QuestionType): boolean {
  if (type === 'numerical') return parseNumeric(answer.numericText) !== undefined;
  return answer.selectedKeys.length > 0;
}

export function isMarked(status: PaletteStatus): boolean {
  return status === 'marked' || status === 'answered-marked';
}

export function statusOf(visited: boolean, marked: boolean, responded: boolean): PaletteStatus {
  if (!visited) return 'not-visited';
  if (responded) return marked ? 'answered-marked' : 'answered';
  return marked ? 'marked' : 'not-answered';
}

function blankAnswer(questionId: Id): AttemptAnswer {
  return { questionId, selectedKeys: [], numericText: '', status: 'not-visited', timeSpentSeconds: 0 };
}

/** Builds the starting state from the questions and what the server (or this device) already has. */
export function createAttemptState(questions: readonly AttemptQuestion[], saved: readonly AttemptAnswer[], nowMs: number): AttemptState {
  const savedById = new Map(saved.map((answer) => [answer.questionId, answer]));
  const answers: Record<Id, AttemptAnswer> = {};
  const types: Record<Id, QuestionType> = {};
  for (const question of questions) {
    answers[question.id] = savedById.get(question.id) ?? blankAnswer(question.id);
    types[question.id] = question.type;
  }

  // Open on the first question that has not been answered, so "Resume" picks up where the student stopped.
  const firstOpen = questions.findIndex((question) => {
    const status = answers[question.id]?.status;
    return status === undefined || status === 'not-visited' || status === 'not-answered' || status === 'marked';
  });

  const state: AttemptState = {
    order: questions.map((question) => question.id),
    types,
    currentIndex: Math.max(0, firstOpen),
    answers,
    dirty: {},
    version: 0,
    enteredAtMs: nowMs,
  };
  return visit(state, state.currentIndex);
}

/** Merges answers kept on this device. Anything that differs from the server copy is marked to be sent. */
export function mergeDraft(state: AttemptState, draft: readonly AttemptAnswer[]): AttemptState {
  let next = state;
  for (const answer of draft) {
    const current = next.answers[answer.questionId];
    if (!current || sameAnswer(current, answer)) continue;
    next = change(next, answer.questionId, () => answer);
  }
  return next;
}

function sameAnswer(a: AttemptAnswer, b: AttemptAnswer): boolean {
  return (
    a.status === b.status &&
    a.numericText === b.numericText &&
    a.timeSpentSeconds === b.timeSpentSeconds &&
    a.selectedKeys.length === b.selectedKeys.length &&
    a.selectedKeys.every((key, index) => key === b.selectedKeys[index])
  );
}

function change(state: AttemptState, questionId: Id, update: (answer: AttemptAnswer) => AttemptAnswer): AttemptState {
  const current = state.answers[questionId];
  if (!current) return state;
  const version = state.version + 1;
  return {
    ...state,
    version,
    answers: { ...state.answers, [questionId]: update(current) },
    dirty: { ...state.dirty, [questionId]: version },
  };
}

/** Adds the time since the student arrived on the current question. */
export function withTimeSpent(state: AttemptState, nowMs: number): AttemptState {
  const id = state.order[state.currentIndex];
  const seconds = Math.max(0, Math.round((nowMs - state.enteredAtMs) / 1000));
  if (id === undefined || seconds === 0) return { ...state, enteredAtMs: nowMs };
  const moved = change(state, id, (answer) => ({ ...answer, timeSpentSeconds: answer.timeSpentSeconds + seconds }));
  return { ...moved, enteredAtMs: nowMs };
}

function visit(state: AttemptState, index: number): AttemptState {
  const id = state.order[index];
  const answer = id === undefined ? undefined : state.answers[id];
  if (id === undefined || !answer) return state;
  const next = { ...state, currentIndex: index };
  if (answer.status !== 'not-visited') return next;
  return change(next, id, (current) => ({ ...current, status: 'not-answered' }));
}

function respond(state: AttemptState, questionId: Id, selectedKeys: string[], numericText: string): AttemptState {
  const type = state.types[questionId];
  if (type === undefined) return state;
  return change(state, questionId, (answer) => {
    const updated = { ...answer, selectedKeys, numericText };
    return { ...updated, status: statusOf(true, isMarked(answer.status), hasResponse(updated, type)) };
  });
}

export function attemptReducer(state: AttemptState, action: AttemptAction): AttemptState {
  switch (action.type) {
    case 'goto': {
      const index = Math.min(Math.max(0, action.index), state.order.length - 1);
      if (index === state.currentIndex) return state;
      return visit(withTimeSpent(state, action.nowMs), index);
    }

    case 'select': {
      const answer = state.answers[action.questionId];
      const type = state.types[action.questionId];
      if (!answer || type === undefined || type === 'numerical') return state;
      if (type === 'multiple') {
        const has = answer.selectedKeys.includes(action.key);
        const keys = has ? answer.selectedKeys.filter((key) => key !== action.key) : [...answer.selectedKeys, action.key].sort();
        return respond(state, action.questionId, keys, '');
      }
      if (answer.selectedKeys.length === 1 && answer.selectedKeys[0] === action.key) return state;
      return respond(state, action.questionId, [action.key], '');
    }

    case 'setNumeric': {
      const cleaned = cleanNumericInput(action.text);
      const answer = state.answers[action.questionId];
      if (cleaned === undefined || !answer || state.types[action.questionId] !== 'numerical' || cleaned === answer.numericText) return state;
      return respond(state, action.questionId, [], cleaned);
    }

    case 'clear': {
      const answer = state.answers[action.questionId];
      if (!answer || (answer.selectedKeys.length === 0 && answer.numericText === '')) return state;
      return respond(state, action.questionId, [], '');
    }

    case 'setMarked': {
      const answer = state.answers[action.questionId];
      const type = state.types[action.questionId];
      if (!answer || type === undefined || isMarked(answer.status) === action.marked) return state;
      return change(state, action.questionId, (current) => ({ ...current, status: statusOf(true, action.marked, hasResponse(current, type)) }));
    }

    case 'synced': {
      const dirty = { ...state.dirty };
      for (const [id, version] of Object.entries(action.versions)) {
        // An answer changed again while it was being saved stays dirty.
        if (dirty[id] === version) delete dirty[id];
      }
      return { ...state, dirty };
    }
  }
}

export const allAnswers = (state: AttemptState): AttemptAnswer[] => state.order.flatMap((id) => (state.answers[id] ? [state.answers[id]] : []));

export function dirtyAnswers(state: AttemptState): { answers: AttemptAnswer[]; versions: Record<Id, number> } {
  const answers: AttemptAnswer[] = [];
  const versions: Record<Id, number> = {};
  for (const [id, version] of Object.entries(state.dirty)) {
    const answer = state.answers[id];
    if (answer) {
      answers.push(answer);
      versions[id] = version;
    }
  }
  return { answers, versions };
}

export type StatusCounts = Record<PaletteStatus, number>;

export function countStatuses(state: AttemptState, ids: readonly Id[] = state.order): StatusCounts {
  const counts: StatusCounts = { 'not-visited': 0, 'not-answered': 0, answered: 0, marked: 0, 'answered-marked': 0 };
  for (const id of ids) {
    const status = state.answers[id]?.status;
    if (status) counts[status] += 1;
  }
  return counts;
}

/** Questions that count as answered: with or without a "review later" mark. */
export const answeredCount = (counts: StatusCounts): number => counts.answered + counts['answered-marked'];
