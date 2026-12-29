import type { AttemptAnswer, PaletteStatus, Question } from '@/types';
import { mix } from './papers/helpers';
import type { Paper } from './papers';

/** How a section went: how many questions were right, wrong and left alone. */
export interface OutcomePlan {
  correct: number;
  wrong: number;
  skipped: number;
}

export type KnownOutcome = 'correct' | 'wrong' | 'skipped';

export interface PastAttemptInput {
  paper: Paper;
  /** The score the attempt must add up to, exactly. */
  targetScore: number;
  /** All the time the student used. The seconds per question add up to this. */
  totalSeconds: number;
  seed: number;
  /** Exact counts for each section, in section order. Left out, they are worked out from the score. */
  plan?: OutcomePlan[];
  /** Questions whose outcome is already known, for example because a saved bookmark says so. */
  known?: Map<string, KnownOutcome>;
}

/** A small stable number from a piece of text, so each test gets its own pattern of answers. */
export function textSeed(text: string): number {
  let hash = 7;
  for (const character of text) hash = (hash * 31 + character.charCodeAt(0)) % 2_147_483_647;
  return hash;
}

const sum = (values: number[]): number => values.reduce((total, value) => total + value, 0);

/** Hands out `total` whole units. Each place keeps its minimum, none goes past its cap, and the rest follow the weights. */
function allocate(total: number, minimums: number[], caps: number[], weights: number[]): number[] {
  const result = [...minimums];
  const weightSum = sum(weights) || 1;
  for (let left = total - sum(minimums); left > 0; left -= 1) {
    let chosen = -1;
    let widest = -Infinity;
    for (let index = 0; index < result.length; index += 1) {
      const current = result[index] ?? 0;
      if (current >= (caps[index] ?? 0)) continue;
      const gap = (total * (weights[index] ?? 0)) / weightSum - current;
      if (gap > widest) {
        widest = gap;
        chosen = index;
      }
    }
    if (chosen < 0) throw new Error('The counts do not fit in the sections.');
    result[chosen] = (result[chosen] ?? 0) + 1;
  }
  return result;
}

interface SectionFacts {
  questions: Question[];
  /** Questions that lose marks when wrong. */
  singles: number;
  knownCorrect: number;
  knownWrong: number;
  knownSkipped: number;
}

function sectionFacts(paper: Paper, known: Map<string, KnownOutcome>): SectionFacts[] {
  const byId = new Map(paper.questions.map((question) => [question.id, question]));
  return paper.sections.map((section) => {
    const questions = section.questionIds.flatMap((id) => {
      const found = byId.get(id);
      return found ? [found] : [];
    });
    const count = (outcome: KnownOutcome): number => questions.filter((question) => known.get(question.id) === outcome).length;
    return {
      questions,
      singles: questions.filter((question) => question.marking.wrong < 0).length,
      knownCorrect: count('correct'),
      knownWrong: count('wrong'),
      knownSkipped: count('skipped'),
    };
  });
}

/** Counts for every section that add up to the score. Wrong answers come only from questions that lose marks. */
function planFromScore(facts: SectionFacts[], target: number, seed: number): OutcomePlan[] {
  const all = facts.flatMap((section) => section.questions);
  const value = all[0]?.marking.correct ?? 4;
  const penalty = Math.abs(all.find((question) => question.marking.wrong < 0)?.marking.wrong ?? 1);
  const minWrong = sum(facts.map((section) => section.knownWrong));
  const minCorrect = sum(facts.map((section) => section.knownCorrect));
  const minSkipped = sum(facts.map((section) => section.knownSkipped));
  const goal = Math.round(target / (value * 3.75));

  let best: { wrong: number; correct: number } | undefined;
  for (let wrong = minWrong; wrong <= sum(facts.map((section) => section.singles)); wrong += 1) {
    const raw = target + wrong * penalty;
    if (raw % value !== 0) continue;
    const correct = raw / value;
    if (correct < minCorrect || correct + wrong > all.length - minSkipped) continue;
    if (!best || Math.abs(wrong - goal) < Math.abs(best.wrong - goal)) best = { wrong, correct };
  }
  if (!best) throw new Error(`No mix of right and wrong answers gives ${target} marks.`);

  const wrongBySection = allocate(
    best.wrong,
    facts.map((section) => section.knownWrong),
    facts.map((section) => section.singles),
    facts.map((section) => section.singles),
  );
  const correctBySection = allocate(
    best.correct,
    facts.map((section) => section.knownCorrect),
    facts.map((section, index) => section.questions.length - section.knownSkipped - (wrongBySection[index] ?? 0)),
    facts.map((section, index) => section.questions.length * (0.85 + (mix(seed, index, 11) % 30) / 100)),
  );
  return facts.map((section, index) => ({
    correct: correctBySection[index] ?? 0,
    wrong: wrongBySection[index] ?? 0,
    skipped: section.questions.length - (correctBySection[index] ?? 0) - (wrongBySection[index] ?? 0),
  }));
}

function chooseOutcomes(facts: SectionFacts[], plan: OutcomePlan[], known: Map<string, KnownOutcome>, seed: number): Map<string, KnownOutcome> {
  const outcomes = new Map<string, KnownOutcome>(known);
  facts.forEach((section, sectionIndex) => {
    const wanted = plan[sectionIndex];
    if (!wanted) throw new Error('The plan has fewer sections than the paper.');
    const pool = section.questions
      .filter((question) => !known.has(question.id))
      .map((question, index) => ({ question, key: mix(seed, index, sectionIndex + 5) }))
      .sort((a, b) => a.key - b.key)
      .map((entry) => entry.question);

    let needWrong = wanted.wrong - section.knownWrong;
    let needCorrect = wanted.correct - section.knownCorrect;
    for (const question of pool) {
      if (needWrong > 0 && question.marking.wrong < 0) {
        outcomes.set(question.id, 'wrong');
        needWrong -= 1;
      }
    }
    for (const question of pool) {
      if (outcomes.has(question.id)) continue;
      if (needCorrect > 0) {
        outcomes.set(question.id, 'correct');
        needCorrect -= 1;
      } else {
        outcomes.set(question.id, 'skipped');
      }
    }
    if (needWrong > 0 || needCorrect > 0) throw new Error('The plan does not fit the section.');
  });
  return outcomes;
}

const KEYS = ['A', 'B', 'C', 'D'];

function answerFor(question: Question, outcome: KnownOutcome, seed: number, index: number): { selectedKeys: string[]; numericText: string; status: PaletteStatus } {
  const flavour = mix(seed, index, 23);
  if (outcome === 'skipped') {
    // Some skipped questions were never opened. Some were opened and left, a few of those marked to come back to.
    const status: PaletteStatus = flavour % 3 === 0 ? 'not-visited' : flavour % 7 === 0 ? 'marked' : 'not-answered';
    return { selectedKeys: [], numericText: '', status };
  }
  const status: PaletteStatus = flavour % 11 === 0 ? 'answered-marked' : 'answered';
  if (question.type === 'numerical') {
    const right = question.numericAnswer?.value ?? 0;
    const value = outcome === 'correct' ? right : right + (flavour % 2 === 0 ? 2 : -3);
    return { selectedKeys: [], numericText: String(value), status };
  }
  if (outcome === 'correct') return { selectedKeys: [...question.correctKeys], numericText: '', status };
  const wrongKeys = (question.options.length > 0 ? question.options.map((option) => option.key) : KEYS).filter((key) => !question.correctKeys.includes(key));
  return { selectedKeys: [wrongKeys[flavour % Math.max(1, wrongKeys.length)] ?? 'A'], numericText: '', status };
}

/** Seconds on each question. Numerical ones take longer, wrong ones a little longer still, skipped ones almost nothing. */
function spreadTime(questions: Question[], outcomes: Map<string, KnownOutcome>, statuses: PaletteStatus[], totalSeconds: number, seed: number): number[] {
  const weights = questions.map((question, index) => {
    const outcome = outcomes.get(question.id) ?? 'skipped';
    const base = question.type === 'numerical' ? 190 : 105;
    const share = outcome === 'skipped' ? (statuses[index] === 'not-visited' ? 0 : 0.15) : outcome === 'wrong' ? 1.2 : 1;
    return base * share * (0.55 + ((mix(seed, index, 31) % 100) / 100) * 0.95);
  });
  const scale = totalSeconds / (sum(weights) || 1);
  const times = weights.map((weight) => Math.round(weight * scale));
  const widest = weights.indexOf(Math.max(...weights));
  if (widest >= 0) times[widest] = Math.max(0, (times[widest] ?? 0) + totalSeconds - sum(times));
  return times;
}

/**
 * Makes the answers of a test the student took earlier, so its result screen has something to show.
 * Everything is worked out from the seed, so the same test always gives the same answers, and they
 * add up to exactly the score the test list already shows.
 */
export function synthesizeAttempt(input: PastAttemptInput): AttemptAnswer[] {
  const { paper, targetScore, totalSeconds, seed } = input;
  const known = input.known ?? new Map<string, KnownOutcome>();
  const facts = sectionFacts(paper, known);
  const plan = input.plan ?? planFromScore(facts, targetScore, seed);
  const outcomes = chooseOutcomes(facts, plan, known, seed);

  const questions = paper.questions;
  const picked = questions.map((question, index) => answerFor(question, outcomes.get(question.id) ?? 'skipped', seed, index));
  const times = spreadTime(
    questions,
    outcomes,
    picked.map((item) => item.status),
    totalSeconds,
    seed,
  );

  return questions.map((question, index) => {
    const item = picked[index];
    return {
      questionId: question.id,
      selectedKeys: item?.selectedKeys ?? [],
      numericText: item?.numericText ?? '',
      status: item?.status ?? 'not-visited',
      timeSpentSeconds: times[index] ?? 0,
    };
  });
}
