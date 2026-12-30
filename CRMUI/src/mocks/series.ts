import { getExamPreset } from '@/config/exams';
import type { ExamId, SeriesTestPreview, TestSeries, TestSeriesDetail } from '@/types';
import { istAt } from './dates';
import { PREVIOUS_YEAR_SERIES_ID, sampleTests } from './student';

interface SeriesSeed {
  slug: string;
  name: string;
  exam: ExamId;
  tagline: string;
  description: string;
  testCount: number;
  testSummary: string;
  price: number;
  mrp: number;
  validityMonths: number;
  enrolled: number;
  features: string[];
  /** Days from today until the next test opens, and the clock time in IST. Leave out for a series that has not started. */
  next?: { inDays: number; hour: number; minute?: number };
  /** Days from today until the series starts. Only for a series that has not started. */
  startsInDays?: number;
  startHour?: number;
  /** The paid tests listed between the full tests. Chapter or sectional tests come from the exam's sections. */
  extras: { mode: 'chapter' | 'sectional' } | { mode: 'named'; names: string[]; questionCount: number; durationMinutes: number };
}

const seeds: SeriesSeed[] = [
  {
    slug: 'jee-main-2027',
    name: 'JEE Main 2027 Test Series',
    exam: 'jee-main',
    tagline: 'Full-length papers in the NTA pattern, with chapter tests in between.',
    description:
      'Twenty-five full-length papers that follow the NTA pattern for JEE Main, plus 60 chapter tests so you can fix one topic at a time. Every test ends with your rank, percentile and a topic-wise breakdown.',
    testCount: 85,
    testSummary: '25 full tests and 60 chapter tests',
    price: 2999,
    mrp: 4500,
    validityMonths: 12,
    enrolled: 1840,
    next: { inDays: 4, hour: 9 },
    extras: { mode: 'chapter' },
    features: [
      '25 full tests in the NTA pattern, 75 questions each',
      '60 chapter tests for Physics, Chemistry and Mathematics',
      'All-India rank and percentile after every test',
      'Written solution for every question',
      'Bookmarks and short practice sets for weak topics',
    ],
  },
  {
    slug: 'jee-advanced-2027',
    name: 'JEE Advanced 2027 Test Series',
    exam: 'jee-advanced',
    tagline: 'Twelve two-paper sets with multiple-answer and numerical questions.',
    description:
      'Twelve full tests, each with Paper 1 and Paper 2, using the marking of JEE Advanced: single answer, multiple answer and numerical questions. Open to students who have cleared JEE Main cut-offs or are preparing for both.',
    testCount: 12,
    testSummary: '12 full tests, two papers each',
    price: 2499,
    mrp: 3500,
    validityMonths: 12,
    enrolled: 612,
    startsInDays: 32,
    startHour: 9,
    extras: { mode: 'chapter' },
    features: [
      '12 full tests, two papers of 54 questions each',
      'Multiple-answer questions with partial marking',
      'Numerical-answer questions with no negative marking',
      'Rank and percentile among all students in the series',
      'Written solution for every question',
    ],
  },
  {
    slug: 'neet-ug-2027',
    name: 'NEET UG 2027 Test Series',
    exam: 'neet-ug',
    tagline: 'Full 180-question papers and chapter tests for Physics, Chemistry and Biology.',
    description:
      'Thirty full-length NEET UG papers of 180 questions in three hours, plus 90 chapter tests. Botany and Zoology are marked separately so you can see where your biology marks come from.',
    testCount: 120,
    testSummary: '30 full tests and 90 chapter tests',
    price: 2999,
    mrp: 4500,
    validityMonths: 12,
    enrolled: 2415,
    next: { inDays: 3, hour: 14 },
    extras: { mode: 'chapter' },
    features: [
      '30 full tests of 180 questions, 720 marks',
      '90 chapter tests across Physics, Chemistry, Botany and Zoology',
      'NCERT-line solutions for every question',
      'All-India rank and percentile after every test',
      'Time spent on each question, so you can see where the clock went',
    ],
  },
  {
    slug: 'upsc-prelims-2027',
    name: 'UPSC Prelims 2027 Test Series',
    exam: 'upsc-prelims',
    tagline: 'General studies papers and CSAT practice, marked the way the UPSC marks them.',
    description:
      'Twenty General Studies Paper 1 tests and ten CSAT tests. Negative marking follows the UPSC rule of one-third of the marks for a wrong answer, and every solution cites the source you should revise from.',
    testCount: 30,
    testSummary: '20 general studies tests and 10 CSAT tests',
    price: 3499,
    mrp: 5000,
    validityMonths: 12,
    enrolled: 1268,
    next: { inDays: 4, hour: 10 },
    extras: { mode: 'named', names: ['CSAT Test 01', 'CSAT Test 02', 'CSAT Test 03'], questionCount: 80, durationMinutes: 120 },
    features: [
      '20 General Studies tests of 100 questions in 2 hours',
      '10 CSAT tests with comprehension and reasoning sets',
      'Negative marking exactly as in the UPSC paper',
      'Source references with every solution',
      'Rank and percentile among all students in the series',
    ],
  },
  {
    slug: 'ssc-cgl-tier-1',
    name: 'SSC CGL Tier 1 Test Series',
    exam: 'ssc-cgl',
    tagline: 'Sixty-minute papers with a section for each of the four subjects.',
    description:
      'Forty full Tier 1 papers of 100 questions in 60 minutes, plus 60 sectional tests. Each paper is split into Reasoning, General Awareness, Quantitative Aptitude and English, so you can see which section is holding your score back.',
    testCount: 100,
    testSummary: '40 full tests and 60 sectional tests',
    price: 799,
    mrp: 1200,
    validityMonths: 12,
    enrolled: 3102,
    next: { inDays: 2, hour: 18 },
    extras: { mode: 'sectional' },
    features: [
      '40 full tests of 100 questions in 60 minutes',
      '60 sectional tests for each of the four subjects',
      'Marking of 2 for right and 0.5 off for wrong',
      'Rank and percentile after every test',
      'Written solution and shortcut for every question',
    ],
  },
  {
    slug: 'bank-po-clerk',
    name: 'Bank PO and Clerk Test Series',
    exam: 'bank-po',
    tagline: 'Prelims and mains papers, with a timer for each section as in the real exam.',
    description:
      'Thirty-five papers for Bank PO and Clerk exams. Prelims papers lock each section after its 20 minutes, just as the real exam does, so you practise moving on when the clock says so.',
    testCount: 35,
    testSummary: '35 prelims and mains tests',
    price: 699,
    mrp: 1000,
    validityMonths: 12,
    enrolled: 1975,
    next: { inDays: 3, hour: 18 },
    extras: { mode: 'sectional' },
    features: [
      '35 prelims and mains tests',
      'Separate timer for each section, locked when it ends',
      'Marking of 1 for right and 0.25 off for wrong',
      'Rank and percentile after every test',
      'Written solution for every question',
    ],
  },
];

function previewTests(seed: SeriesSeed): SeriesTestPreview[] {
  const preset = getExamPreset(seed.exam);
  const firstHour = seed.next?.hour ?? seed.startHour ?? 9;
  const firstMinute = seed.next?.minute ?? 0;
  const firstDay = seed.next?.inDays ?? seed.startsInDays ?? 3;

  const tests: SeriesTestPreview[] = [
    {
      id: `${seed.slug}-t01`,
      name: 'Full Test 01',
      kind: 'full',
      isFree: true,
      // The free sample is already open, so it shows as "Open now".
      opensAt: istAt(-1, 9),
      closesAt: null,
      questionCount: preset.totalQuestions,
      durationMinutes: preset.durationMinutes,
    },
    {
      id: `${seed.slug}-t02`,
      name: 'Full Test 02',
      kind: 'full',
      isFree: false,
      opensAt: istAt(firstDay, firstHour, firstMinute),
      closesAt: null,
      questionCount: preset.totalQuestions,
      durationMinutes: preset.durationMinutes,
    },
  ];

  const extras = seed.extras;
  if (extras.mode === 'named') {
    extras.names.forEach((name, i) => {
      tests.push({
        id: `${seed.slug}-x0${i + 1}`,
        name,
        kind: 'full',
        isFree: false,
        opensAt: istAt(firstDay + 2 + i * 2, firstHour, firstMinute),
        closesAt: null,
        questionCount: extras.questionCount,
        durationMinutes: extras.durationMinutes,
      });
    });
  } else {
    const isSectional = extras.mode === 'sectional';
    for (let i = 0; i < 3; i += 1) {
      const section = preset.sections[i % preset.sections.length];
      if (!section) continue;
      tests.push({
        id: `${seed.slug}-x0${i + 1}`,
        name: isSectional ? `Sectional: ${section.name}` : `Chapter test: ${section.name}`,
        kind: extras.mode,
        isFree: false,
        opensAt: istAt(firstDay + 2 + i * 2, firstHour, firstMinute),
        closesAt: null,
        questionCount: isSectional ? section.questionCount : 25,
        durationMinutes: isSectional ? (section.durationMinutes ?? Math.round((preset.durationMinutes * section.questionCount) / preset.totalQuestions)) : 45,
      });
    }
  }

  tests.push({
    id: `${seed.slug}-t03`,
    name: 'Full Test 03',
    kind: 'full',
    isFree: false,
    opensAt: istAt(firstDay + 7, firstHour, firstMinute),
    closesAt: null,
    questionCount: preset.totalQuestions,
    durationMinutes: preset.durationMinutes,
  });

  return tests;
}

function toDetail(seed: SeriesSeed): TestSeriesDetail {
  return {
    id: `ser-${seed.slug}`,
    slug: seed.slug,
    name: seed.name,
    exam: seed.exam,
    kind: 'test-series',
    tagline: seed.tagline,
    description: seed.description,
    testCount: seed.testCount,
    freeTestCount: 1,
    price: seed.price,
    mrp: seed.mrp,
    validityMonths: seed.validityMonths,
    status: 'published',
    enrolled: seed.enrolled,
    features: seed.features,
    languages: ['en'],
    testSummary: seed.testSummary,
    nextTestAt: seed.next ? istAt(seed.next.inDays, seed.next.hour, seed.next.minute ?? 0) : null,
    startsAt: seed.startsInDays !== undefined ? istAt(seed.startsInDays, seed.startHour ?? 9) : null,
    tests: previewTests(seed),
  };
}

const previousYear: TestSeriesDetail = {
  id: PREVIOUS_YEAR_SERIES_ID,
  slug: 'jee-main-previous-year',
  name: 'JEE Main previous-year papers (sample)',
  exam: 'jee-main',
  kind: 'previous-year',
  tagline: 'Free to try, no sign-in needed for the first five.',
  description: 'Sample papers for trying the app. They are not real exam papers.',
  testCount: sampleTests.length,
  freeTestCount: 0,
  price: 0,
  mrp: 0,
  validityMonths: 12,
  status: 'published',
  enrolled: 0,
  features: ['Free for everyone', 'Solutions after you submit'],
  languages: ['en', 'hi'],
  testSummary: `${sampleTests.length} full tests`,
  nextTestAt: null,
  startsAt: null,
  tests: sampleTests.map((test) => ({ id: test.id, name: test.name, kind: test.kind, isFree: true, opensAt: test.opensAt, closesAt: null, questionCount: 75, durationMinutes: test.durationMinutes })),
};

export const seriesDetails: TestSeriesDetail[] = [previousYear, ...seeds.map(toDetail)];

/** The list view needs everything except the test previews. */
export const seriesList: TestSeries[] = seriesDetails.map(({ tests: _tests, description: _description, ...series }) => series);
