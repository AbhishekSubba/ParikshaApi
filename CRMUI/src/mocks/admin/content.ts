import type { ExamFamily, QuestionType } from '@/types';
import { mix, num, pick, tex } from '../papers/helpers';
import {
  chemistryNumerical,
  chemistrySingle,
  mathsNumerical,
  mathsSingle,
  physicsNumerical,
  physicsSingle,
  wrongOf,
  type Draft,
  type Template,
} from '../papers/templates';

/** One generated question before it gets an id, a status and a date. Text fields are HTML. */
export interface RawQuestion {
  subject: string;
  topic: string;
  type: QuestionType;
  stem: string;
  /** Empty for numerical questions. */
  options: string[];
  correctKeys: string[];
  numeric?: { value: number; tolerance: number };
  solution: string;
}

const KEYS = ['A', 'B', 'C', 'D'] as const;

// ------------------------------------------------------------------ Helpers

/** Four options with the right one at a mixed-up place. `distractors` must hold at least three other values. */
function choices(correct: string, distractors: readonly string[], seed: number): { options: string[]; correctKeys: string[] } {
  const chosen: string[] = [];
  for (let step = 0; chosen.length < 3 && step < distractors.length * 2; step += 1) {
    const candidate = pick(distractors, seed + step * 7);
    if (candidate !== correct && !chosen.includes(candidate)) chosen.push(candidate);
  }
  const index = mix(seed, 3) % 4;
  const options = [...chosen];
  options.splice(index, 0, correct);
  return { options, correctKeys: [KEYS[index] ?? 'A'] };
}

function single(subject: string, topic: string, stem: string, correct: string, distractors: readonly string[], seed: number, solution: string): RawQuestion {
  return { subject, topic, type: 'single', stem, ...choices(correct, distractors, seed), solution };
}

// ------------------------------------------------------------------ JEE and NEET: the paper templates

function fromDraft(subject: string, draft: Draft, numerical: boolean, seed: number): RawQuestion {
  const base = { subject, topic: draft.topic, stem: draft.stem.en, solution: draft.solution };
  if (numerical) {
    return { ...base, type: 'numerical', options: [], correctKeys: [], numeric: { value: draft.answer, tolerance: 0 } };
  }
  const taken = new Set<number>([draft.answer]);
  const wrong = wrongOf(draft).map((candidate) => {
    let value = candidate;
    while (taken.has(value)) value += 1;
    taken.add(value);
    return value;
  });
  const index = seed % 4;
  const values = [...wrong];
  values.splice(index, 0, draft.answer);
  return { ...base, type: 'single', options: values.map((value) => draft.show(value)), correctKeys: [KEYS[index] ?? 'A'] };
}

function fromTemplates(subject: string, singles: Template[], numericals: Template[], variant: number): RawQuestion {
  const numerical = variant % 5 === 4;
  const list = numerical ? numericals : singles;
  const template = pick(list, Math.floor(variant / 5) + variant);
  return fromDraft(subject, template(variant), numerical, mix(variant, 11));
}

/** Questions where more than one option is right, written by hand. */
const multipleCorrect: RawQuestion[] = [
  {
    subject: 'Physics',
    topic: 'Electrostatics',
    type: 'multiple',
    stem: 'A conducting sphere of radius R carries a charge Q. Which of the following statements is/are correct?',
    options: [
      'The electric field inside the sphere is zero.',
      'The potential is the same at every point of the sphere.',
      'The charge sits on the outer surface.',
      'The electric field just outside the surface is zero.',
    ],
    correctKeys: ['A', 'B', 'C'],
    solution: 'In electrostatic equilibrium the field inside a conductor is zero, the whole conductor is at one potential and the charge stays on the outer surface. The field just outside is not zero.',
  },
  {
    subject: 'Physics',
    topic: 'Laws of Motion',
    type: 'multiple',
    stem: 'A block rests on a rough horizontal surface and a small horizontal force is applied to it, too small to move it. Which of the following are correct?',
    options: [
      'The friction force equals the applied force.',
      'The friction force is at its limiting value.',
      'The net force on the block is zero.',
      'The friction force is directed opposite to the applied force.',
    ],
    correctKeys: ['A', 'C', 'D'],
    solution: 'The block does not move, so the net force is zero and static friction balances the applied force. It is below its limiting value.',
  },
  {
    subject: 'Chemistry',
    topic: 'Chemical Bonding',
    type: 'multiple',
    stem: 'Which of the following molecules have a non-zero dipole moment?',
    options: ['H₂O', 'CO₂', 'NH₃', 'BF₃'],
    correctKeys: ['A', 'C'],
    solution: 'Water is bent and ammonia is pyramidal, so their bond dipoles do not cancel. CO₂ is linear and BF₃ is trigonal planar, so theirs cancel.',
  },
  {
    subject: 'Chemistry',
    topic: 'Ionic Equilibrium',
    type: 'multiple',
    stem: 'Which of the following solutions act as buffers?',
    options: ['CH₃COOH and CH₃COONa', 'NH₄OH and NH₄Cl', 'HCl and NaCl', 'NaOH and NaCl'],
    correctKeys: ['A', 'B'],
    solution: 'A buffer is a weak acid with its salt, or a weak base with its salt. HCl and NaOH are strong, so their mixtures do not buffer.',
  },
  {
    subject: 'Mathematics',
    topic: 'Quadratic Equations',
    type: 'multiple',
    stem: `The roots of ${tex('x^2 - 5x + 6 = 0')} are α and β. Which of the following are correct?`,
    options: [`${tex('\\alpha + \\beta = 5')}`, `${tex('\\alpha \\beta = 6')}`, `${tex('|\\alpha - \\beta| = 1')}`, `${tex('\\alpha^2 + \\beta^2 = 20')}`],
    correctKeys: ['A', 'B', 'C'],
    solution: `The roots are 2 and 3. Their sum is 5, their product is 6 and their difference is 1. The sum of squares is 13, not 20.`,
  },
  {
    subject: 'Mathematics',
    topic: 'Probability',
    type: 'multiple',
    stem: 'Two fair dice are thrown. Which of the following probabilities are correct?',
    options: [
      `The sum is 7: ${tex('\\frac{1}{6}')}`,
      `Both show the same number: ${tex('\\frac{1}{6}')}`,
      `The sum is 12: ${tex('\\frac{1}{12}')}`,
      `The sum is at least 11: ${tex('\\frac{1}{12}')}`,
    ],
    correctKeys: ['A', 'B', 'D'],
    solution: 'There are 36 outcomes. A sum of 7 has 6, a double has 6, a sum of 12 has 1 and a sum of 11 or 12 has 3.',
  },
];

// ------------------------------------------------------------------ Fact tables for the other exams

interface Fact {
  topic: string;
  stem: string;
  answer: string;
}

const polity: Fact[] = [
  ['14', 'Equality before law'],
  ['15', 'Prohibition of discrimination on grounds of religion, race, caste, sex or place of birth'],
  ['17', 'Abolition of untouchability'],
  ['21', 'Protection of life and personal liberty'],
  ['21A', 'Right to education for children aged six to fourteen'],
  ['24', 'Prohibition of employment of children in factories'],
  ['32', 'The right to move the Supreme Court for fundamental rights'],
  ['44', 'A uniform civil code for citizens'],
  ['51A', 'Fundamental duties'],
  ['72', 'The President’s power to grant pardons'],
  ['110', 'The definition of a Money Bill'],
  ['123', 'The President’s power to make ordinances'],
  ['148', 'The Comptroller and Auditor-General of India'],
  ['280', 'The Finance Commission'],
  ['324', 'Superintendence of elections by the Election Commission'],
].map(([article, meaning]) => ({
  topic: ['44', '51A'].includes(article ?? '')
    ? 'Directive principles and duties'
    : ['72', '110', '123'].includes(article ?? '')
      ? 'Executive and legislature'
      : ['148', '280', '324'].includes(article ?? '')
        ? 'Constitutional bodies'
        : 'Fundamental rights',
  stem: `Article ${article ?? ''} of the Constitution of India deals with:`,
  answer: meaning ?? '',
}));

const battles: [string, string][] = [
  ['Battle of Plassey', '1757'],
  ['First Battle of Panipat', '1526'],
  ['Second Battle of Panipat', '1556'],
  ['Third Battle of Panipat', '1761'],
  ['Battle of Buxar', '1764'],
  ['Battle of Haldighati', '1576'],
  ['Second Battle of Tarain', '1192'],
  ['Battle of Khanwa', '1527'],
  ['Battle of Talikota', '1565'],
  ['Battle of Chausa', '1539'],
  ['Battle of Wandiwash', '1760'],
];
const history: Fact[] = battles.map(([name, year]) => ({ topic: Number(year) < 1700 ? 'Medieval India' : 'Modern India', stem: `The ${name} was fought in:`, answer: year }));

const capitals: [string, string][] = [
  ['Maharashtra', 'Mumbai'],
  ['Gujarat', 'Gandhinagar'],
  ['Rajasthan', 'Jaipur'],
  ['Karnataka', 'Bengaluru'],
  ['Kerala', 'Thiruvananthapuram'],
  ['Tamil Nadu', 'Chennai'],
  ['Telangana', 'Hyderabad'],
  ['Odisha', 'Bhubaneswar'],
  ['Assam', 'Dispur'],
  ['Bihar', 'Patna'],
  ['Madhya Pradesh', 'Bhopal'],
  ['Himachal Pradesh', 'Shimla'],
  ['Chhattisgarh', 'Raipur'],
  ['Jharkhand', 'Ranchi'],
  ['West Bengal', 'Kolkata'],
  ['Uttar Pradesh', 'Lucknow'],
];
const rivers: [string, string][] = [
  ['Ganga', 'Gangotri Glacier'],
  ['Godavari', 'Trimbak, near Nashik'],
  ['Krishna', 'Mahabaleshwar'],
  ['Narmada', 'Amarkantak'],
  ['Yamuna', 'Yamunotri Glacier'],
  ['Kaveri', 'Talakaveri in the Brahmagiri hills'],
  ['Tapi', 'Multai in Madhya Pradesh'],
];
const geography: Fact[] = [
  ...capitals.map(([state, capital]) => ({ topic: 'Indian geography', stem: `What is the capital of ${state}?`, answer: capital })),
  ...rivers.map(([river, source]) => ({ topic: 'Rivers and drainage', stem: `The river ${river} rises near:`, answer: source })),
];

const abbreviations: [string, string][] = [
  ['CRR', 'Cash Reserve Ratio'],
  ['SLR', 'Statutory Liquidity Ratio'],
  ['MSP', 'Minimum Support Price'],
  ['GDP', 'Gross Domestic Product'],
  ['CPI', 'Consumer Price Index'],
  ['WPI', 'Wholesale Price Index'],
  ['NPA', 'Non-Performing Asset'],
  ['FDI', 'Foreign Direct Investment'],
  ['GST', 'Goods and Services Tax'],
  ['NEFT', 'National Electronic Funds Transfer'],
  ['RTGS', 'Real Time Gross Settlement'],
  ['UPI', 'Unified Payments Interface'],
];
const economy: Fact[] = abbreviations.slice(0, 8).map(([short, long]) => ({ topic: ['CRR', 'SLR'].includes(short) ? 'Monetary policy' : ['CPI', 'WPI'].includes(short) ? 'Inflation' : 'National income and trade', stem: `In economics, ${short} stands for:`, answer: long }));
const bankingTerms: Fact[] = abbreviations.map(([short, long]) => ({ topic: 'Banking terms', stem: `In banking, ${short} stands for:`, answer: long }));

const botany: Fact[] = [
  ['Photosynthesis', 'The light reaction of photosynthesis takes place in the:', 'Thylakoid membrane'],
  ['Photosynthesis', 'The enzyme that fixes carbon dioxide in the Calvin cycle is:', 'RuBisCO'],
  ['Plant Physiology', 'Water moves from the roots to the leaves mainly because of:', 'Transpiration pull'],
  ['Plant Kingdom', 'Which of the following is a gymnosperm?', 'Cycas'],
  ['Cell Cycle', 'The stage of mitosis in which chromosomes line up at the equator is:', 'Metaphase'],
  ['Cell Cycle', 'Crossing over takes place during:', 'Prophase I of meiosis'],
  ['Plant Physiology', 'The hormone that promotes cell elongation in plants is:', 'Auxin'],
  ['Plant Physiology', 'Stomata open when the guard cells become:', 'Turgid'],
].map(([topic, stem, answer]) => ({ topic: topic ?? '', stem: stem ?? '', answer: answer ?? '' }));

const zoology: Fact[] = [
  ['Human Physiology', 'The functional unit of the kidney is the:', 'Nephron'],
  ['Human Physiology', 'Insulin is secreted by the:', 'Beta cells of the islets of Langerhans'],
  ['Human Physiology', 'The pacemaker of the human heart is the:', 'SA node'],
  ['Human Physiology', 'The hormone that raises blood calcium is:', 'Parathyroid hormone'],
  ['Genetics', 'A cross between an F1 hybrid and its recessive parent is called a:', 'Test cross'],
  ['Genetics', 'Down syndrome is caused by:', 'Trisomy of chromosome 21'],
  ['Human Reproduction', 'Fertilisation in humans normally occurs in the:', 'Ampulla of the fallopian tube'],
  ['Evolution', 'Darwin studied the variation in finches on the:', 'Galápagos Islands'],
].map(([topic, stem, answer]) => ({ topic: topic ?? '', stem: stem ?? '', answer: answer ?? '' }));

const antonyms: [string, string][] = [
  ['candid', 'guarded'],
  ['frugal', 'extravagant'],
  ['benevolent', 'malevolent'],
  ['ephemeral', 'permanent'],
  ['obscure', 'clear'],
  ['scarce', 'abundant'],
  ['rigid', 'flexible'],
  ['timid', 'bold'],
  ['vague', 'precise'],
  ['diligent', 'lazy'],
  ['hostile', 'friendly'],
  ['arrogant', 'humble'],
  ['transparent', 'opaque'],
  ['optimistic', 'pessimistic'],
];
const synonyms: [string, string][] = [
  ['abundant', 'plentiful'],
  ['brief', 'concise'],
  ['rapid', 'swift'],
  ['assist', 'help'],
  ['enormous', 'huge'],
  ['conceal', 'hide'],
  ['costly', 'expensive'],
  ['ancient', 'old'],
];
const vocabulary: Fact[] = [
  ...antonyms.map(([word, opposite]) => ({ topic: 'Antonyms', stem: `Choose the word most nearly opposite in meaning to “${word}”.`, answer: opposite })),
  ...synonyms.map(([word, same]) => ({ topic: 'Synonyms', stem: `Choose the word closest in meaning to “${word}”.`, answer: same })),
];

function fromFacts(subject: string, facts: Fact[], variant: number, solutionLead: string): RawQuestion {
  const fact = pick(facts, variant);
  const pool = facts.map((entry) => entry.answer);
  return single(subject, fact.topic, fact.stem, fact.answer, pool, variant, `${solutionLead} ${fact.answer}.`);
}

// ------------------------------------------------------------------ Quantitative aptitude and reasoning

function plainNumber(value: number): string {
  return num(value);
}

function numbers(correct: number, seed: number, step: number): { options: string[]; correctKeys: string[] } {
  const wrong = [correct + step, correct - step, correct + 2 * step, correct * 2, correct + 3 * step].filter((value) => value !== correct && value > 0);
  return choices(
    plainNumber(correct),
    wrong.map(plainNumber),
    seed,
  );
}

const quant: ((variant: number) => RawQuestion)[] = [
  (v) => {
    const p = pick([12, 15, 20, 25, 30, 35, 40, 45], v);
    const n = pick([240, 360, 480, 600, 800, 1200], v + 3);
    const answer = (p * n) / 100;
    return { subject: 'Quantitative aptitude', topic: 'Percentages', type: 'single', stem: `What is ${p}% of ${n}?`, ...numbers(answer, v, Math.max(2, Math.round(answer / 10))), solution: `${p}% of ${n} is ${p} × ${n} ÷ 100 = ${plainNumber(answer)}.` };
  },
  (v) => {
    const speed = pick([8, 10, 12, 15], v);
    const seconds = pick([10, 12, 15, 20], v + 1);
    const platform = pick([150, 200, 250, 300], v + 2);
    const length = speed * seconds;
    const answer = (length + platform) / speed;
    return {
      subject: 'Quantitative aptitude',
      topic: 'Time, speed and distance',
      type: 'single',
      stem: `A train ${length} m long passes a pole in ${seconds} seconds. How long will it take to cross a platform ${platform} m long?`,
      ...numbers(answer, v, 5),
      solution: `The speed is ${length} ÷ ${seconds} = ${speed} m/s. The train covers ${length} + ${platform} = ${length + platform} m, which takes ${plainNumber(answer)} seconds.`,
    };
  },
  (v) => {
    const cost = pick([400, 500, 800, 1000, 1200, 1500], v);
    const gain = pick([10, 15, 20, 25], v + 1);
    const answer = (cost * (100 + gain)) / 100;
    return { subject: 'Quantitative aptitude', topic: 'Profit and loss', type: 'single', stem: `An article bought for ₹${cost} is sold at a profit of ${gain}%. Its selling price is:`, ...numbers(answer, v, 20), solution: `The selling price is ${cost} × ${100 + gain} ÷ 100 = ₹${plainNumber(answer)}.` };
  },
  (v) => {
    const principal = pick([2000, 2500, 4000, 5000, 8000], v);
    const rate = pick([4, 5, 6, 8], v + 1);
    const years = pick([2, 3, 4, 5], v + 2);
    const answer = (principal * rate * years) / 100;
    return { subject: 'Quantitative aptitude', topic: 'Simple and compound interest', type: 'single', stem: `The simple interest on ₹${principal} at ${rate}% per annum for ${years} years is:`, ...numbers(answer, v, 40), solution: `Simple interest is ${principal} × ${rate} × ${years} ÷ 100 = ₹${plainNumber(answer)}.` };
  },
  (v) => {
    const first = pick([20, 24, 30, 36], v);
    const second = first + pick([2, 3, 4], v + 1);
    const answer = 6 * second - 5 * first;
    return { subject: 'Quantitative aptitude', topic: 'Averages', type: 'single', stem: `The average of five numbers is ${first}. When a sixth number is included, the average becomes ${second}. The sixth number is:`, ...numbers(answer, v, 3), solution: `The new total is 6 × ${second} = ${6 * second} and the old total is 5 × ${first} = ${5 * first}. The sixth number is ${plainNumber(answer)}.` };
  },
  (v) => {
    const [a, b] = pick<[number, number]>([[12, 6], [20, 30], [15, 10], [12, 24], [40, 60], [18, 9]], v);
    const answer = (a * b) / (a + b);
    return { subject: 'Quantitative aptitude', topic: 'Time and work', type: 'single', stem: `A can finish a piece of work in ${a} days and B can finish it in ${b} days. Working together, they will finish it in:`, ...numbers(answer, v, 2), solution: `Together they do 1/${a} + 1/${b} of the work in a day, so they need ${a} × ${b} ÷ ${a + b} = ${plainNumber(answer)} days.` };
  },
];

const reasoning: ((variant: number) => RawQuestion)[] = [
  (v) => {
    const start = pick([3, 5, 7, 11], v);
    const step = pick([3, 4, 6, 7], v + 1);
    const terms = [0, 1, 2, 3].map((i) => start + i * step);
    const answer = start + 4 * step;
    return { subject: 'Reasoning', topic: 'Number series', type: 'single', stem: `Find the next term of the series: ${terms.join(', ')}, ?`, ...numbers(answer, v, step), solution: `Each term is ${step} more than the one before, so the next term is ${terms[3] ?? 0} + ${step} = ${answer}.` };
  },
  (v) => {
    const start = pick([2, 3, 5], v);
    const ratio = pick([2, 3], v + 1);
    const terms = [0, 1, 2, 3].map((i) => start * ratio ** i);
    const answer = start * ratio ** 4;
    return { subject: 'Reasoning', topic: 'Number series', type: 'single', stem: `Find the next term of the series: ${terms.join(', ')}, ?`, ...numbers(answer, v, start), solution: `Each term is ${ratio} times the one before, so the next term is ${terms[3] ?? 0} × ${ratio} = ${answer}.` };
  },
  (v) => {
    const offset = pick([1, 2, 3, 4], v);
    const terms = [1, 2, 3, 4].map((i) => (i + offset) ** 2);
    const answer = (5 + offset) ** 2;
    return { subject: 'Reasoning', topic: 'Number series', type: 'single', stem: `Find the next term of the series: ${terms.join(', ')}, ?`, ...numbers(answer, v, 3), solution: `The terms are the squares of ${[1, 2, 3, 4].map((i) => i + offset).join(', ')}, so the next is ${5 + offset}² = ${answer}.` };
  },
];

// ------------------------------------------------------------------ Entry point

/** The subjects each exam family has in the bank. */
export const subjectsByExam: Record<ExamFamily, string[]> = {
  jee: ['Physics', 'Chemistry', 'Mathematics'],
  neet: ['Physics', 'Chemistry', 'Botany', 'Zoology'],
  upsc: ['Polity', 'History', 'Geography', 'Economy'],
  ssc: ['Quantitative aptitude', 'English', 'Reasoning', 'General awareness'],
  banking: ['Quantitative aptitude', 'English', 'Reasoning', 'Banking awareness'],
};

/** A generated question for one subject. The same variant number always gives the same question. */
export function generate(exam: ExamFamily, subject: string, variant: number): RawQuestion {
  switch (subject) {
    case 'Physics':
      if (exam === 'jee' && variant % 13 === 7) return pick(multipleCorrect.filter((q) => q.subject === 'Physics'), variant);
      return fromTemplates('Physics', physicsSingle, physicsNumerical, variant);
    case 'Chemistry':
      if (exam === 'jee' && variant % 13 === 7) return pick(multipleCorrect.filter((q) => q.subject === 'Chemistry'), variant);
      return fromTemplates('Chemistry', chemistrySingle, chemistryNumerical, variant);
    case 'Mathematics':
      if (variant % 13 === 7) return pick(multipleCorrect.filter((q) => q.subject === 'Mathematics'), variant);
      return fromTemplates('Mathematics', mathsSingle, mathsNumerical, variant);
    case 'Botany':
      return fromFacts('Botany', botany, variant, 'The answer is');
    case 'Zoology':
      return fromFacts('Zoology', zoology, variant, 'The answer is');
    case 'Polity':
      return fromFacts('Polity', polity, variant, 'The article deals with');
    case 'History':
      return fromFacts('History', history, variant, 'The year is');
    case 'Geography':
      return fromFacts('Geography', geography, variant, 'The answer is');
    case 'Economy':
      return fromFacts('Economy', economy, variant, 'The full form is');
    case 'Banking awareness':
      return fromFacts('Banking awareness', bankingTerms, variant, 'The full form is');
    case 'English':
      return fromFacts('English', vocabulary, variant, 'The answer is');
    case 'General awareness':
      return fromFacts('General awareness', [...geography, ...economy, ...polity], variant, 'The answer is');
    case 'Reasoning':
      return pick(reasoning, variant)(variant);
    default:
      return pick(quant, variant)(variant);
  }
}

