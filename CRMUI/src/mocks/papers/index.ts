import { buildBondingPaper } from './bonding';
import { buildChemistryChapterPaper, buildJeeMainPaper } from './generate';
import type { Paper } from './paper';

export type { Paper } from './paper';

const cache = new Map<string, Paper>();

/**
 * The paper behind a test id, or nothing when the demo has none.
 *
 * jm-tNN  a generated JEE Main paper, 75 questions
 * pq-tNN  a generated paper for the previous-year series. It is a sample, not a real exam paper
 * ch-t05  Chemical Bonding, written by hand, 30 questions
 * ch-tNN  a generated chemistry chapter paper, 30 questions
 */
export function paperFor(testId: string): Paper | undefined {
  const cached = cache.get(testId);
  if (cached) return cached;

  const main = /^jm-t(\d+)$/.exec(testId);
  const sample = /^pq-t(\d+)$/.exec(testId);
  const chapter = /^ch-t(\d+)$/.exec(testId);
  let built: Paper | undefined;
  if (main?.[1]) built = buildJeeMainPaper(testId, Number(main[1]));
  else if (sample?.[1]) built = buildJeeMainPaper(testId, 40 + Number(sample[1]));
  else if (chapter?.[1]) built = Number(chapter[1]) === 5 ? buildBondingPaper(testId) : buildChemistryChapterPaper(testId, Number(chapter[1]));

  if (built) cache.set(testId, built);
  return built;
}
