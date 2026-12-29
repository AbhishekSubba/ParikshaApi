import type { TemplateVariable } from '@/types';

/** The words a template may carry in square brackets. A template with any other bracketed word is refused. */
export const templateVariables: readonly TemplateVariable[] = ['Student name', 'Amount', 'Batch name', 'Due date', 'Test name', 'Test time'];

const pattern = /\[([^\]]+)\]/g;

/** The variables a text uses, once each, in the order they first appear. Words that are not allowed are left out. */
export function variablesIn(body: string): TemplateVariable[] {
  const found: TemplateVariable[] = [];
  for (const match of body.matchAll(pattern)) {
    const word = match[1];
    const known = templateVariables.find((variable) => variable === word);
    if (known && !found.includes(known)) found.push(known);
  }
  return found;
}

/** Bracketed words that are not on the allowed list. WhatsApp would refuse the template. */
export function unknownVariablesIn(body: string): string[] {
  const unknown: string[] = [];
  for (const match of body.matchAll(pattern)) {
    const word = match[1] ?? '';
    if (!templateVariables.some((variable) => variable === word) && !unknown.includes(word)) unknown.push(word);
  }
  return unknown;
}

/** Puts a person's details into a template. A variable with no value stays in its brackets. */
export function fillTemplate(body: string, values: Partial<Record<TemplateVariable, string>>): string {
  return body.replace(pattern, (whole, word: string) => {
    const known = templateVariables.find((variable) => variable === word);
    return (known ? values[known] : undefined) ?? whole;
  });
}

/** Splits a template into plain text and variables, so the preview can print the variables in bold. */
export function templateParts(body: string): { text: string; variable: boolean }[] {
  const parts: { text: string; variable: boolean }[] = [];
  let last = 0;
  for (const match of body.matchAll(pattern)) {
    const start = match.index ?? 0;
    if (start > last) parts.push({ text: body.slice(last, start), variable: false });
    parts.push({ text: match[0], variable: true });
    last = start + match[0].length;
  }
  if (last < body.length) parts.push({ text: body.slice(last), variable: false });
  return parts;
}
