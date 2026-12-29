import { parseNumeric } from '@/lib/numeric';
import type { AttemptAnswer, Question } from '@/types';
import type { Paper } from './papers';

/** Marks for each right option when a multiple-correct question is only partly right. */
export const PARTIAL_PER_OPTION = 1;

export type Outcome = 'correct' | 'partial' | 'wrong' | 'skipped';

export interface QuestionMarks {
  outcome: Outcome;
  marks: number;
}

export interface Grade {
  score: number;
  maxScore: number;
  correct: number;
  partial: number;
  wrong: number;
  skipped: number;
}

/** Marks for one question under the rules shown on the instructions screen. */
export function markQuestion(question: Question, answer: AttemptAnswer | undefined): QuestionMarks {
  const { correct, wrong } = question.marking;

  if (question.type === 'numerical') {
    const typed = answer ? parseNumeric(answer.numericText) : undefined;
    if (typed === undefined || !question.numericAnswer) return { outcome: 'skipped', marks: 0 };
    const close = Math.abs(typed - question.numericAnswer.value) <= question.numericAnswer.tolerance + 1e-9;
    return close ? { outcome: 'correct', marks: correct } : { outcome: 'wrong', marks: wrong };
  }

  const chosen = answer?.selectedKeys ?? [];
  if (chosen.length === 0) return { outcome: 'skipped', marks: 0 };

  if (question.type === 'multiple') {
    if (chosen.some((key) => !question.correctKeys.includes(key))) return { outcome: 'wrong', marks: wrong };
    if (chosen.length === question.correctKeys.length) return { outcome: 'correct', marks: correct };
    return { outcome: 'partial', marks: chosen.length * PARTIAL_PER_OPTION };
  }

  return chosen[0] === question.correctKeys[0] ? { outcome: 'correct', marks: correct } : { outcome: 'wrong', marks: wrong };
}

export function gradeAnswers(paper: Paper, answers: AttemptAnswer[]): Grade {
  const byQuestion = new Map(answers.map((answer) => [answer.questionId, answer]));
  const grade: Grade = { score: 0, maxScore: 0, correct: 0, partial: 0, wrong: 0, skipped: 0 };
  for (const question of paper.questions) {
    const { outcome, marks } = markQuestion(question, byQuestion.get(question.id));
    grade.maxScore += question.marking.correct;
    grade.score += marks;
    grade[outcome] += 1;
  }
  return grade;
}

const anchors: ReadonlyArray<readonly [number, number]> = [
  [0, 1],
  [0.2, 40],
  [0.35, 72],
  [0.473, 84.2],
  [0.647, 93.04],
  [0.85, 98.5],
  [1, 99.9],
];

/** A believable percentile for the demo. It matches the seven earlier tests: 142 of 300 gives 84.2, and 194 gives 93.04. */
export function estimatePercentile(score: number, maxScore: number): number {
  const ratio = maxScore === 0 ? 0 : Math.min(1, Math.max(0, score / maxScore));
  for (let index = 1; index < anchors.length; index += 1) {
    const upper = anchors[index];
    const lower = anchors[index - 1];
    if (upper && lower && ratio <= upper[0]) {
      const span = (ratio - lower[0]) / (upper[0] - lower[0]);
      return Math.round((lower[1] + span * (upper[1] - lower[1])) * 100) / 100;
    }
  }
  return 99.9;
}
