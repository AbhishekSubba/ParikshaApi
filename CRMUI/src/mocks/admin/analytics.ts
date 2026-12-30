import { ApiError } from '@/api/errors';
import { marksForQuestions, neededQuestions } from '@/lib/testRules';
import type { AnalyticsQuery, HardQuestion, ScoreBucket, SubjectAverage, TestAnalytics } from '@/types';
import { mix, pick } from '../papers/helpers';
import { plainText } from '../text';
import { allQuestions } from './bank';
import { getBatch } from './people';
import { findTest } from './tests';

const toppers = [
  ['Ishaan Kulkarni', 'Pune'],
  ['Ananya Iyer', 'Bengaluru'],
  ['Vedant Joshi', 'Nagpur'],
  ['Saanvi Reddy', 'Hyderabad'],
  ['Arjun Malhotra', 'Delhi'],
  ['Myra Shah', 'Ahmedabad'],
  ['Dhruv Mishra', 'Lucknow'],
  ['Kavya Nair', 'Kochi'],
] as const;

/** The bars on the design board. They add up to 3,434 there, so they are scaled to the number who attempted. */
const designShape = [58, 214, 468, 612, 704, 598, 402, 228, 109, 41];

/** Spreads a total over buckets by their weights so that the counts add up exactly. */
function apportion(total: number, weights: number[]): number[] {
  const sum = weights.reduce((a, b) => a + b, 0);
  const exact = weights.map((weight) => (weight / sum) * total);
  const counts = exact.map(Math.floor);
  let left = total - counts.reduce((a, b) => a + b, 0);
  const byRemainder = exact.map((value, index) => ({ index, rest: value - Math.floor(value) })).sort((a, b) => b.rest - a.rest);
  for (const { index } of byRemainder) {
    if (left <= 0) break;
    counts[index] = (counts[index] ?? 0) + 1;
    left -= 1;
  }
  return counts;
}

function bellShape(meanRatio: number): number[] {
  return Array.from({ length: 10 }, (_, i) => {
    const middle = (i + 0.5) / 10;
    return Math.exp(-((middle - meanRatio) ** 2) / (2 * 0.17 ** 2)) + 0.002;
  });
}

function bucketsOf(totalMarks: number, counts: number[]): ScoreBucket[] {
  const width = totalMarks / 10;
  return counts.map((count, index) => ({
    from: Math.round(index * width),
    to: index === 9 ? totalMarks : Math.round((index + 1) * width) - 1,
    count,
  }));
}

function shorten(text: string): string {
  return text.length > 64 ? `${text.slice(0, 61)}…` : text;
}

/** Results for a test that has ended, for every batch or for one. */
export function analyticsFor(query: AnalyticsQuery): TestAnalytics {
  const record = findTest(query.testId);
  if (!record) throw new ApiError(404, { code: 'TEST_NOT_FOUND', message: 'We could not find this test. It may have been deleted.' });
  if (record.status !== 'ended') {
    throw new ApiError(409, { code: 'TEST_NOT_FINISHED', message: 'Results appear here once the test has ended.' });
  }

  const detail = record.draft;
  const totalMarks = marksForQuestions(detail.exam, neededQuestions(detail.sections));
  const isDesignTest = record.id === 'jm-t07';
  const seed = mix(record.id.length, ...record.id.split('').map((letter) => letter.charCodeAt(0)));

  let registered = record.registered;
  let attempted = isDesignTest ? 5012 : Math.round(registered * (0.86 + (seed % 50) / 1000));
  const batch = query.batchId ? getBatch(query.batchId) : undefined;
  if (batch) {
    registered = Math.min(batch.seatsFilled, registered);
    attempted = Math.round(registered * (0.9 + (seed % 40) / 1000));
  }

  // Students in a batch score a little above the whole group, and the top score is theirs.
  const meanRatio = isDesignTest ? 142 / 300 : 0.4 + (seed % 14) / 100;
  const batchLift = batch ? 0.04 : 0;
  const average = Math.round(totalMarks * (meanRatio + batchLift));
  const median = Math.round(average * 0.97);
  const distributionCounts = apportion(attempted, isDesignTest && !batch ? designShape : bellShape(meanRatio + batchLift));

  const topper = isDesignTest && !batch ? toppers[0] : pick(toppers, seed + (batch ? 3 : 0));
  const highest = isDesignTest && !batch ? 296 : Math.round(totalMarks * (batch ? 0.9 : 0.97 - (seed % 6) / 100));

  const sectionsTotal = neededQuestions(detail.sections);
  const subjectAverages: SubjectAverage[] = detail.sections.map((section, index) => {
    const max = Math.round(marksForQuestions(detail.exam, section.questionCount));
    if (isDesignTest && !batch) {
      return { name: section.name, average: [41, 52, 49][index] ?? 45, max: 100 };
    }
    const ratio = meanRatio + batchLift + (((mix(seed, index) % 17) - 8) / 100);
    return { name: section.name, average: Math.round(max * Math.min(0.95, Math.max(0.1, ratio)) * 10) / 10, max };
  });

  // The hardest questions are taken from the paper itself, at set places in it.
  const byId = new Map(allQuestions().map((question) => [question.id, question] as const));
  const ordered = detail.sections.flatMap((section) => section.questionIds);
  const positions = isDesignTest ? [14, 52, 38, 71] : [3, 9, 15, 21].map((offset, i) => 1 + ((offset * 7 + mix(seed, i)) % Math.max(1, sectionsTotal)));
  const correctPercents = isDesignTest ? [31, 24, 29, 18] : [34, 29, 24, 19].map((value, i) => value - (mix(seed, i + 9) % 5));
  const times = isDesignTest ? [192, 228, 140, 245] : [150, 180, 205, 230].map((value, i) => value + (mix(seed, i + 4) % 40));
  const hardest: HardQuestion[] = [];
  positions.forEach((position, index) => {
    const id = ordered[position - 1];
    const question = id ? byId.get(id) : undefined;
    if (!id || !question) return;
    hardest.push({
      questionId: id,
      number: position,
      stemShort: shorten(plainText(question.stem.html)),
      subject: question.subject,
      topic: question.topic,
      correctPercent: correctPercents[index] ?? 25,
      averageTimeSeconds: times[index] ?? 180,
    });
  });
  hardest.sort((a, b) => a.correctPercent - b.correctPercent);

  return {
    testId: record.id,
    testName: record.draft.name,
    heldOn: (record.draft.opensAt ?? record.updatedAt).slice(0, 10),
    registered,
    attempted,
    totalMarks,
    averageScore: average,
    medianScore: median,
    highestScore: highest,
    topperName: topper?.[0] ?? 'Not available',
    topperCity: topper?.[1] ?? '',
    medianTimeSeconds: isDesignTest && !batch ? 9660 : Math.round(record.draft.durationMinutes * 60 * (0.8 + (seed % 14) / 100)),
    durationMinutes: record.draft.durationMinutes,
    distribution: bucketsOf(totalMarks, distributionCounts),
    subjectAverages,
    hardest,
  };
}

