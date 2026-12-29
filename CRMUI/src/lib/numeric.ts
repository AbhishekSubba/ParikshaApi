/** Turns what was typed into a number. Returns nothing when it is not a number yet, for example "−" or ".". */
export function parseNumeric(text: string): number | undefined {
  const cleaned = text.trim().replace('−', '-');
  if (cleaned === '' || cleaned === '-' || cleaned === '.' || cleaned === '-.') return undefined;
  const value = Number(cleaned);
  return Number.isFinite(value) ? value : undefined;
}

const MAX_LENGTH = 12;

/**
 * Cleans text typed into a numerical answer box: one optional minus at the start, digits, and one decimal point.
 * Returns nothing when the text cannot be a number, so the caller can ignore the keystroke.
 */
export function cleanNumericInput(text: string): string | undefined {
  const normal = text.replace('−', '-').replace(/\s/g, '');
  if (normal.length > MAX_LENGTH) return undefined;
  return /^-?\d*\.?\d*$/.test(normal) ? normal : undefined;
}
