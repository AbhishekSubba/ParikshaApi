import type { RichText } from '@/types';

export const html = (value: string): RichText => ({ html: value });

/** A formula. The question screen turns it into typeset maths with KaTeX. */
export function tex(latex: string): string {
  const safe = latex.replace(/&/g, '&amp;').replace(/"/g, '&quot;').replace(/</g, '&lt;');
  return `<span data-latex="${safe}"></span>`;
}

/** Takes the item at a position and wraps round at the end, so any whole number is a valid position. */
export function pick<T>(items: readonly T[], index: number): T {
  const item = items[((index % items.length) + items.length) % items.length];
  if (item === undefined) throw new Error('pick() needs a list with at least one item');
  return item;
}

/** 12 becomes "12", 2.5 becomes "2.5", −3 becomes "−3" with a real minus sign. */
export function num(value: number): string {
  const rounded = Math.round(value * 100) / 100;
  return String(rounded).replace('-', '−');
}

/** A small stable number from a few whole numbers. The same paper is built every time. */
export function mix(...parts: number[]): number {
  let hash = 17;
  for (const part of parts) hash = (hash * 31 + part * 2654435761) % 2147483647;
  return Math.abs(hash);
}

export const unit =
  (symbol: string) =>
  (value: number): string =>
    `${num(value)} ${symbol}`;

export const plain = (value: number): string => num(value);
export const signed = (value: number): string => (value > 0 ? `+${num(value)}` : num(value));

/** Three wrong answers for a number: double, half and triple, skipping any that repeat. */
export function nearbyWrong(answer: number): [number, number, number] {
  const candidates = [answer * 2, answer / 2, answer * 3, answer * 4, answer + 5, answer + 10];
  const seen = new Set<number>([answer]);
  const out: number[] = [];
  for (const candidate of candidates) {
    const rounded = Math.round(candidate * 100) / 100;
    if (!seen.has(rounded) && rounded > 0) {
      seen.add(rounded);
      out.push(rounded);
    }
    if (out.length === 3) break;
  }
  const [a = answer + 1, b = answer + 2, c = answer + 3] = out;
  return [a, b, c];
}
