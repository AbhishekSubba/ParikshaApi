import { toCsv, type CsvValue } from '@/lib/csv';
import type { TestAnalytics } from '@/types';

/** The words for the CSV, already translated. The file is read in a spreadsheet, so the words follow the language of the screen. */
export interface SummaryLabels {
  heldOn: string;
  registered: string;
  attempted: string;
  averageScore: string;
  medianScore: string;
  highestScore: string;
  topper: string;
  medianTimeMinutes: string;
  totalMarks: string;
  distribution: string;
  marks: string;
  students: string;
  subjects: string;
  subject: string;
  average: string;
  outOf: string;
  hardest: string;
  question: string;
  topic: string;
  correctPercent: string;
  averageTimeSeconds: string;
}

/** The numbers on the analytics screen as rows for a spreadsheet. */
export function summaryRows(data: TestAnalytics, labels: SummaryLabels): CsvValue[][] {
  const rows: CsvValue[][] = [
    [data.testName],
    [labels.heldOn, data.heldOn],
    [labels.registered, data.registered],
    [labels.attempted, data.attempted],
    [labels.totalMarks, data.totalMarks],
    [labels.averageScore, data.averageScore],
    [labels.medianScore, data.medianScore],
    [labels.highestScore, data.highestScore],
    [labels.topper, `${data.topperName}, ${data.topperCity}`],
    [labels.medianTimeMinutes, Math.round((data.medianTimeSeconds / 60) * 10) / 10],
    [],
    [labels.distribution],
    [labels.marks, labels.students],
    ...data.distribution.map((bucket): CsvValue[] => [`${bucket.from}-${bucket.to}`, bucket.count]),
    [],
    [labels.subjects],
    [labels.subject, labels.average, labels.outOf],
    ...data.subjectAverages.map((item): CsvValue[] => [item.name, item.average, item.max]),
    [],
    [labels.hardest],
    [labels.question, labels.subject, labels.topic, labels.correctPercent, labels.averageTimeSeconds],
    ...data.hardest.map((item): CsvValue[] => [item.number, item.subject, item.topic, item.correctPercent, Math.round(item.averageTimeSeconds)]),
  ];
  return rows;
}

export function summaryCsv(data: TestAnalytics, labels: SummaryLabels): string {
  return toCsv(summaryRows(data, labels));
}

/** "JEE Main 2027 · Full Test 07" becomes "jee-main-2027-full-test-07-summary.csv". */
export function summaryFileName(testName: string): string {
  const slug = testName
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '');
  return `${slug || 'test'}-summary.csv`;
}

/** The share of registered students who sat the test, as a whole percentage. */
export function attemptedPercent(data: Pick<TestAnalytics, 'attempted' | 'registered'>): number {
  return data.registered === 0 ? 0 : Math.round((data.attempted / data.registered) * 100);
}
