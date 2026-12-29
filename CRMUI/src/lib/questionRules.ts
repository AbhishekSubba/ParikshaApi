import type { QuestionInput, RichText } from '@/types';

/** The words in a piece of rich text. A formula counts as content even though it has no letters. */
export function textOf(value: RichText | undefined): string {
  if (!value) return '';
  const hasFormula = /data-latex="[^"]+"/.test(value.html);
  const text = value.html
    .replace(/<[^>]*>/g, ' ')
    .replace(/&nbsp;/g, ' ')
    .replace(/\s+/g, ' ')
    .trim();
  return text.length > 0 ? text : hasFormula ? '∑' : '';
}

export function isBlank(value: RichText | undefined): boolean {
  return textOf(value).length === 0;
}

export type ChecklistId = 'stem' | 'passage' | 'options' | 'answer' | 'numeric' | 'solution';

export interface ChecklistItem {
  id: ChecklistId;
  done: boolean;
}

const needsOptions = (type: QuestionInput['type']): boolean => type !== 'numerical';

/**
 * What a question still needs before it can be published. The editor shows this list and the
 * server checks the same rules, so a question that passes here is accepted there.
 */
export function checklistFor(question: QuestionInput): ChecklistItem[] {
  const items: ChecklistItem[] = [{ id: 'stem', done: !isBlank(question.stem) }];

  if (question.type === 'passage') {
    items.push({ id: 'passage', done: Boolean(question.passage) && !isBlank(question.passage?.body) });
  }

  if (needsOptions(question.type)) {
    items.push({ id: 'options', done: question.options.length === 4 && question.options.every((option) => !isBlank(option.text)) });
    const minimum = 1;
    const chosen = question.correctKeys.filter((key) => question.options.some((option) => option.key === key));
    const exactlyOne = question.type !== 'multiple';
    items.push({ id: 'answer', done: exactlyOne ? chosen.length === 1 : chosen.length >= minimum });
  } else {
    const answer = question.numericAnswer;
    items.push({ id: 'numeric', done: answer !== undefined && Number.isFinite(answer.value) && answer.tolerance >= 0 });
  }

  items.push({ id: 'solution', done: !isBlank(question.solution) });
  return items;
}

export function isPublishable(question: QuestionInput): boolean {
  return checklistFor(question).every((item) => item.done);
}
