import { CheckCircle2, CircleDot, MinusCircle, XCircle, type LucideIcon } from 'lucide-react';
import type { QuestionOutcome, ReviewQuestion } from '@/types';

export type OutcomeFilter = 'all' | QuestionOutcome;

export interface OutcomeLook {
  icon: LucideIcon;
  /** Badge tone. The icon and the word always go with it, so colour is never the only signal. */
  tone: 'success' | 'warning' | 'destructive' | 'neutral';
  /** Tailwind classes for the round marker in front of a row. */
  marker: string;
}

export const outcomeLook: Record<QuestionOutcome, OutcomeLook> = {
  correct: { icon: CheckCircle2, tone: 'success', marker: 'bg-success-soft text-success-text' },
  partial: { icon: CircleDot, tone: 'warning', marker: 'bg-warning-soft text-warning-text' },
  wrong: { icon: XCircle, tone: 'destructive', marker: 'bg-destructive-soft text-destructive-text' },
  skipped: { icon: MinusCircle, tone: 'neutral', marker: 'bg-muted text-muted-foreground' },
};

export const outcomeOrder: QuestionOutcome[] = ['correct', 'partial', 'wrong', 'skipped'];

export type OutcomeCounts = Record<OutcomeFilter, number>;

export function countOutcomes(questions: ReviewQuestion[]): OutcomeCounts {
  const counts: OutcomeCounts = { all: questions.length, correct: 0, partial: 0, wrong: 0, skipped: 0 };
  for (const question of questions) counts[question.outcome] += 1;
  return counts;
}

/** The filter chips that make sense for this attempt. "Partial" is left out when no question was partly right. */
export function visibleFilters(counts: OutcomeCounts): OutcomeFilter[] {
  return (['all', 'correct', 'partial', 'wrong', 'skipped'] as const).filter((value) => value !== 'partial' || counts.partial > 0);
}

export function topicKey(subject: string, topic: string): string {
  return `${subject}\u0000${topic}`;
}

export interface TopicFilter {
  subject: string;
  topic: string;
}

export function applyFilters(questions: ReviewQuestion[], outcome: OutcomeFilter, topic: TopicFilter | null): ReviewQuestion[] {
  return questions.filter((question) => {
    if (outcome !== 'all' && question.outcome !== outcome) return false;
    if (topic && (question.subject !== topic.subject || question.topic !== topic.topic)) return false;
    return true;
  });
}
