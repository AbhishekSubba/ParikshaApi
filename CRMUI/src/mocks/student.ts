import type {
  Bookmark,
  EnrolledSeries,
  LeaderboardEntry,
  LeaderboardScope,
  LeaderboardView,
  Payment,
  PercentilePoint,
  StudentDashboard,
  StudentPreferences,
  StudentTest,
} from '@/types';
import { istAt } from './dates';

const MAIN_SERIES_ID = 'ser-jee-main-2027';
const CHEM_SERIES_ID = 'ser-chem-chapter-tests';

const pad = (n: number): string => String(n).padStart(2, '0');

interface Perf {
  score: number;
  percentile: number;
}

/** Aarav's seven full tests so far. The latest one is the 194 / 300 shown on the landing page. */
const mainPerf: Perf[] = [
  { score: 142, percentile: 84.2 },
  { score: 151, percentile: 86.1 },
  { score: 160, percentile: 88.4 },
  { score: 156, percentile: 87.3 },
  { score: 172, percentile: 90.0 },
  { score: 181, percentile: 91.1 },
  { score: 194, percentile: 93.04 },
];

const chemPerf: Perf[] = [
  { score: 84, percentile: 88.5 },
  { score: 92, percentile: 90.2 },
  { score: 76, percentile: 85.7 },
  { score: 100, percentile: 92.8 },
];

const chemTopics = [
  'Some Basic Concepts of Chemistry',
  'Structure of Atom',
  'Periodic Classification',
  'Thermodynamics',
  'Chemical Bonding',
  'Chemical Equilibrium',
  'Ionic Equilibrium',
  'Redox Reactions',
  'Electrochemistry',
  'Chemical Kinetics',
  'Coordination Compounds',
  'Organic Chemistry: General Principles',
];

function buildMainTests(): StudentTest[] {
  return Array.from({ length: 25 }, (_, index) => {
    const n = index + 1;
    const perf = mainPerf[index];
    const base = {
      id: `jm-t${pad(n)}`,
      seriesId: MAIN_SERIES_ID,
      seriesLabel: 'JEE Main 2027',
      name: `Full Test ${pad(n)}`,
      kind: 'full' as const,
      // One paper a week on Sunday morning. Test 08 opens four days from today.
      opensAt: istAt((n - 8) * 7 + 4, 9),
      durationMinutes: 180,
      totalMarks: 300,
    };
    if (perf) {
      return { ...base, status: 'completed' as const, attemptId: `att-jm-${pad(n)}`, score: perf.score, percentile: perf.percentile };
    }
    return { ...base, status: 'upcoming' as const };
  });
}

function buildChemTests(): StudentTest[] {
  return chemTopics.map((topic, index) => {
    const n = index + 1;
    const perf = chemPerf[index];
    const base = {
      id: `ch-t${pad(n)}`,
      seriesId: CHEM_SERIES_ID,
      seriesLabel: 'Chemistry Chapter Tests',
      name: topic,
      kind: 'chapter' as const,
      opensAt: istAt((n - 5) * 7 - 2, 9),
      durationMinutes: 45,
      totalMarks: 120,
    };
    if (perf) {
      return { ...base, status: 'completed' as const, attemptId: `att-ch-${pad(n)}`, score: perf.score, percentile: perf.percentile };
    }
    // Chemical Bonding was opened two days ago and is half done.
    if (n === 5) return { ...base, status: 'in-progress' as const, attemptId: 'att-ch-05' };
    return { ...base, status: 'upcoming' as const };
  });
}

export const PREVIOUS_YEAR_SERIES_ID = 'ser-jee-main-previous-year';

/** Free papers that are always open. They belong to everyone, so they are not on the student's own list until one is started. */
export const sampleTests: StudentTest[] = Array.from({ length: 7 }, (_, index) => ({
  id: `pq-t${pad(index + 1)}`,
  seriesId: PREVIOUS_YEAR_SERIES_ID,
  seriesLabel: 'JEE Main previous-year papers (sample)',
  name: `Sample paper ${index + 1}`,
  kind: 'full' as const,
  opensAt: istAt(-30, 9),
  durationMinutes: 180,
  totalMarks: 300,
  status: 'live' as const,
}));

export const studentTests: StudentTest[] = [...buildMainTests(), ...buildChemTests(), ...sampleTests];

function mean(values: number[]): number | null {
  if (values.length === 0) return null;
  return values.reduce((sum, value) => sum + value, 0) / values.length;
}

/** Built fresh on every call, so a test that was just started or finished shows in the counts. */
export function buildEnrolled(): EnrolledSeries[] {
  const defs = [
    { id: MAIN_SERIES_ID, name: 'JEE Main 2027 Test Series', validTill: '2027-11-30' },
    { id: CHEM_SERIES_ID, name: 'Chemistry Chapter Tests', validTill: '2027-09-01' },
  ];
  return defs.map((def) => {
    const tests = studentTests.filter((test) => test.seriesId === def.id);
    const done = tests.filter((test) => test.status === 'completed');
    const next = tests
      .filter((test) => test.status !== 'completed')
      .sort((a, b) => a.opensAt.localeCompare(b.opensAt))[0];
    return {
      id: def.id,
      name: def.name,
      validTill: def.validTill,
      totalTests: tests.length,
      completedTests: done.length,
      avgPercentile: mean(done.flatMap((test) => (test.percentile === undefined ? [] : [test.percentile]))),
      next: next ? { name: next.name, status: next.status, opensAt: next.opensAt } : null,
    };
  });
}

export function buildDashboard(): StudentDashboard {
  const completed = studentTests.filter((test) => test.status === 'completed');
  const percentiles = completed.flatMap((test) => (test.percentile === undefined ? [] : [test.percentile]));

  const trend: PercentilePoint[] = studentTests
    .filter((test) => test.seriesId === MAIN_SERIES_ID && test.status === 'completed' && test.percentile !== undefined)
    .slice(-7)
    .map((test, index) => ({ label: `T${index + 1}`, value: test.percentile ?? 0 }));
  const last = trend[trend.length - 1];
  const before = trend[trend.length - 2];

  const nextTest =
    studentTests
      .filter((test) => (test.status === 'upcoming' || test.status === 'live') && test.seriesId !== PREVIOUS_YEAR_SERIES_ID)
      .sort((a, b) => a.opensAt.localeCompare(b.opensAt))[0] ?? null;

  const inProgress = studentTests.find((test) => test.status === 'in-progress');

  return {
    nextTest,
    resume:
      inProgress && inProgress.attemptId
        ? { attemptId: inProgress.attemptId, testId: inProgress.id, testName: inProgress.name, answered: 18, totalQuestions: 30, minutesLeft: 24 }
        : null,
    stats: { testsTaken: completed.length, avgPercentile: mean(percentiles), dayStreak: 4 },
    percentileTrend: trend,
    percentileChange: last && before ? last.value - before.value : null,
    series: buildEnrolled(),
  };
}

// ---------------------------------------------------------------- Leaderboard

interface Peer {
  name: string;
  city: string;
}

const peersBy: Record<LeaderboardScope, Peer[]> = {
  'all-india': [
    { name: 'Ishaan Kulkarni', city: 'Pune' },
    { name: 'Ananya Iyer', city: 'Chennai' },
    { name: 'Rohan Deshmukh', city: 'Nagpur' },
    { name: 'Meera Nair', city: 'Kochi' },
    { name: 'Harsh Vardhan Singh', city: 'Jaipur' },
  ],
  'my-batch': [
    { name: 'Neel Bhosale', city: 'Pune' },
    { name: 'Sakshi Patil', city: 'Pune' },
    { name: 'Omkar Jadhav', city: 'Pune' },
    { name: 'Riya Kulkarni', city: 'Pune' },
    { name: 'Yash Gaikwad', city: 'Pune' },
  ],
  'my-city': [
    { name: 'Tanmay Joshi', city: 'Pune' },
    { name: 'Isha Deshpande', city: 'Pune' },
    { name: 'Arjun Pawar', city: 'Pune' },
    { name: 'Kritika Shinde', city: 'Pune' },
    { name: 'Sarthak More', city: 'Pune' },
  ],
};

/** Score of the leader as a share of the maximum, for the top five places. */
const topShares = [0.987, 0.973, 0.963, 0.957, 0.947];
const initialsPool = ['R. M.', 'K. T.', 'S. P.', 'A. B.', 'N. G.', 'V. R.'];

function entry(rank: number, displayName: string, city: string, score: number, isYou = false): LeaderboardEntry {
  return { rank, displayName, city, score, isYou };
}

export function buildLeaderboard(test: StudentTest, scope: LeaderboardScope, yourName: string): LeaderboardView {
  const maxScore = test.totalMarks;
  const yourScore = test.score ?? 0;
  const allIndiaTotal = test.kind === 'full' ? 18452 : 6120;
  const total = scope === 'all-india' ? allIndiaTotal : scope === 'my-city' ? Math.round(allIndiaTotal * 0.077) : 64;
  const percentile = test.percentile ?? 0;

  const rank = Math.max(1, Math.round((1 - percentile / 100) * total));
  const scopedPercentile = scope === 'all-india' ? percentile : Math.round(((total - rank) / total) * 10_000) / 100;
  const peers = peersBy[scope];

  const top: LeaderboardEntry[] = peers.map((peer, index) => {
    const place = index + 1;
    if (place === rank) return entry(place, yourName, peer.city, yourScore, true);
    if (place < rank) return entry(place, peer.name, peer.city, Math.round(maxScore * (topShares[index] ?? 0.9)));
    return entry(place, peer.name, peer.city, Math.max(0, yourScore - (place - rank)));
  });

  const near: LeaderboardEntry[] = [];
  if (rank > 1) near.push(entry(rank - 1, initialsPool[rank % initialsPool.length] ?? 'R. M.', '', yourScore));
  near.push(entry(rank, yourName, '', yourScore, true));
  if (rank < total) near.push(entry(rank + 1, initialsPool[(rank + 1) % initialsPool.length] ?? 'K. T.', '', Math.max(0, yourScore - 1)));

  return {
    testId: test.id,
    testName: `${test.seriesLabel} · ${test.name}`,
    scope,
    totalStudents: total,
    you: { rank, score: yourScore, maxScore, percentile: scopedPercentile },
    top,
    near,
  };
}

// ---------------------------------------------------------------- Bookmarks

export const initialBookmarks: Bookmark[] = [
  {
    id: 'bm-01',
    questionId: 'Q-10482',
    subject: 'Physics',
    topic: 'Gravitation',
    stemPreview: 'A satellite revolves around the Earth in a circular orbit of radius r. Find its total mechanical energy.',
    source: 'Full Test 07 · Q14',
    outcome: 'wrong',
    correctAnswer: '−GMm / 2r',
    solution:
      'In a circular orbit the kinetic energy is GMm / 2r and the potential energy is −GMm / r. Adding the two gives a total energy of −GMm / 2r. The negative sign tells you the satellite is bound to the Earth.',
  },
  {
    id: 'bm-02',
    questionId: 'Q-10517',
    subject: 'Chemistry',
    topic: 'Chemical Bonding',
    stemPreview: 'Which of these species has a bond order of 2.5 according to molecular orbital theory? (A) O₂ (B) O₂⁺ (C) O₂⁻ (D) N₂',
    source: 'Full Test 06 · Q41',
    outcome: 'correct',
    correctAnswer: '(B) O₂⁺',
    solution:
      'Bond order is half of the bonding electrons minus the antibonding electrons. O₂ has 10 bonding and 6 antibonding electrons, so its bond order is 2. O₂⁺ loses one antibonding electron, which gives 10 and 5, so the bond order is 2.5.',
  },
  {
    id: 'bm-03',
    questionId: 'Q-10633',
    subject: 'Maths',
    topic: 'Permutations',
    stemPreview: 'The number of ways to arrange the letters of the word BANANA so that no two A’s are together is:',
    source: 'Full Test 05 · Q58',
    outcome: 'skipped',
    correctAnswer: '12',
    solution:
      'First arrange the other three letters B, N, N. That can be done in 3 ways. They leave 4 gaps, and the three A’s must go into 3 different gaps, which can be chosen in 4 ways. The total is 3 × 4 = 12.',
  },
  {
    id: 'bm-04',
    questionId: 'Q-10391',
    subject: 'Physics',
    topic: 'Rotational motion',
    stemPreview: 'A solid sphere rolls without slipping down an incline. What fraction of its total kinetic energy is rotational?',
    source: 'Full Test 07 · Q9',
    outcome: 'wrong',
    correctAnswer: '2 / 7',
    solution:
      'For a solid sphere I = (2/5)MR². With rolling, the rotational energy is (1/5)Mv² and the translational energy is (1/2)Mv². The total is (7/10)Mv², so the rotational share is (1/5) ÷ (7/10) = 2/7.',
  },
  {
    id: 'bm-05',
    questionId: 'Q-10288',
    subject: 'Physics',
    topic: 'Current electricity',
    stemPreview: 'A 12 V battery of internal resistance 1 Ω is connected to a 5 Ω resistor. What is the terminal voltage?',
    source: 'Full Test 04 · Q22',
    outcome: 'correct',
    correctAnswer: '10 V',
    solution: 'The current is 12 ÷ (5 + 1) = 2 A. The terminal voltage is the voltage across the 5 Ω resistor, which is 2 × 5 = 10 V.',
  },
  {
    id: 'bm-06',
    questionId: 'Q-10455',
    subject: 'Physics',
    topic: 'Ray optics',
    stemPreview: 'The refractive index of glass is 1.5. What is the critical angle for light going from glass into air?',
    source: 'Full Test 06 · Q17',
    outcome: 'wrong',
    correctAnswer: 'sin⁻¹(2/3), about 41.8°',
    solution: 'At the critical angle the refracted ray grazes the surface, so sin C = 1 ÷ 1.5 = 2/3. That gives C = sin⁻¹(2/3), which is about 41.8°.',
  },
  {
    id: 'bm-07',
    questionId: 'Q-10702',
    subject: 'Chemistry',
    topic: 'Thermodynamics',
    stemPreview: 'What is the change in internal energy ΔU for an isothermal expansion of an ideal gas?',
    source: 'Thermodynamics · Q6',
    outcome: 'wrong',
    correctAnswer: 'Zero',
    solution:
      'The internal energy of an ideal gas depends only on its temperature. The temperature does not change in an isothermal process, so ΔU = 0. The heat absorbed is then equal to the work done by the gas.',
  },
  {
    id: 'bm-08',
    questionId: 'Q-10744',
    subject: 'Chemistry',
    topic: 'Chemical equilibrium',
    stemPreview: 'For N₂ + 3H₂ ⇌ 2NH₃, what happens to the equilibrium when the pressure is increased at constant temperature?',
    source: 'Full Test 05 · Q38',
    outcome: 'correct',
    correctAnswer: 'It shifts towards ammonia',
    solution: 'The left side has 4 moles of gas and the right side has 2. A higher pressure favours the side with fewer moles, so more NH₃ forms.',
  },
  {
    id: 'bm-09',
    questionId: 'Q-10351',
    subject: 'Chemistry',
    topic: 'Periodic properties',
    stemPreview: 'Which of N, O, F and Ne has the highest first ionisation energy?',
    source: 'Full Test 03 · Q33',
    outcome: 'skipped',
    correctAnswer: 'Ne',
    solution: 'Ionisation energy rises across a period as the nuclear charge grows. Neon has a full outer shell and sits at the end of the period, so it needs the most energy to lose an electron.',
  },
  {
    id: 'bm-10',
    questionId: 'Q-10815',
    subject: 'Maths',
    topic: 'Definite integrals',
    stemPreview: 'Find the value of the integral of 1 ÷ (1 + x²) from x = 0 to x = 1.',
    source: 'Full Test 06 · Q70',
    outcome: 'correct',
    correctAnswer: 'π / 4',
    solution: 'The antiderivative is tan⁻¹ x. At x = 1 it is π/4 and at x = 0 it is 0, so the value is π/4.',
  },
  {
    id: 'bm-11',
    questionId: 'Q-10860',
    subject: 'Maths',
    topic: 'Probability',
    stemPreview: 'Two fair dice are thrown together. What is the probability that the sum of the numbers is 8?',
    source: 'Full Test 04 · Q66',
    outcome: 'wrong',
    correctAnswer: '5 / 36',
    solution: 'The pairs that add up to 8 are (2,6), (3,5), (4,4), (5,3) and (6,2). That is 5 outcomes out of 36.',
  },
  {
    id: 'bm-12',
    questionId: 'Q-10921',
    subject: 'Maths',
    topic: 'Determinants',
    stemPreview: 'If A is a 3 × 3 matrix with determinant 4, what is the determinant of 2A?',
    source: 'Full Test 07 · Q62',
    outcome: 'skipped',
    correctAnswer: '32',
    solution: 'For an n × n matrix, det(kA) = kⁿ × det(A). Here n = 3 and k = 2, so det(2A) = 8 × 4 = 32.',
  },
];

// ---------------------------------------------------------------- Payments

/** Newest first. */
export const initialPayments: Payment[] = [
  {
    id: 'pay-004',
    title: 'JEE Advanced 2027 Test Series',
    amount: 2499,
    status: 'failed',
    method: 'UPI',
    paidAt: '2026-11-28',
    note: 'The bank declined it. No money was taken.',
    seriesSlug: 'jee-advanced-2027',
  },
  { id: 'pay-003', title: 'Chemistry Chapter Tests', amount: 799, status: 'paid', method: 'Visa card ending 4417', paidAt: '2026-09-02' },
  { id: 'pay-002', title: 'JEE Main 2027 Test Series', amount: 2999, status: 'paid', method: 'UPI', paidAt: '2026-08-14' },
  {
    id: 'pay-001',
    title: 'Physics Crash Course',
    amount: 1499,
    status: 'refunded',
    method: 'UPI',
    paidAt: '2026-06-03',
    note: 'Refund reached your account on 9 Jun 2026.',
  },
];

// ---------------------------------------------------------------- Preferences

export const defaultPreferences: StudentPreferences = {
  questionLanguage: 'en',
  whatsappReminders: true,
  showNameOnLeaderboard: true,
  weeklyEmail: false,
};
