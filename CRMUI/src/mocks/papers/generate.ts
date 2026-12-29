import type { Difficulty, Question, QuestionOption } from '@/types';
import { html, mix, pick } from './helpers';
import type { Paper } from './paper';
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
} from './templates';

const KEYS = ['A', 'B', 'C', 'D'] as const;
const difficulties: Difficulty[] = ['easy', 'medium', 'medium', 'hard'];

/** The four option values with the right one at a steady but mixed-up position. No two options may match. */
function optionValues(draft: Draft, seed: number): { values: number[]; correctIndex: number } {
  const taken = new Set<number>([draft.answer]);
  const wrong = wrongOf(draft).map((candidate) => {
    let value = candidate;
    while (taken.has(value)) value += 1;
    taken.add(value);
    return value;
  });
  const correctIndex = seed % 4;
  const values = [...wrong];
  values.splice(correctIndex, 0, draft.answer);
  return { values, correctIndex };
}

interface BuildArgs {
  idPrefix: string;
  subject: string;
  number: number;
  seed: number;
  draft: Draft;
  numerical: boolean;
}

function buildQuestion({ idPrefix, subject, number, seed, draft, numerical }: BuildArgs): Question {
  const id = `${idPrefix}-${String(number).padStart(2, '0')}`;
  const base = {
    id,
    exam: 'jee' as const,
    subject,
    topic: draft.topic,
    difficulty: pick(difficulties, seed),
    stem: html(draft.stem.en),
    solution: html(draft.solution),
    status: 'published' as const,
    usedInTests: 1,
    updatedAt: '2026-11-20',
    createdBy: 'Rajesh Kulkarni',
  };

  if (numerical) {
    return {
      ...base,
      type: 'numerical',
      options: [],
      correctKeys: [],
      numericAnswer: { value: draft.answer, tolerance: 0 },
      marking: { correct: 4, wrong: 0 },
      translations: { hi: { stem: html(draft.stem.hi), options: [], solution: html(draft.solution) } },
    };
  }

  const { values, correctIndex } = optionValues(draft, seed);
  const options: QuestionOption[] = values.map((value, index) => ({ key: KEYS[index] ?? 'A', text: html(draft.show(value)) }));
  return {
    ...base,
    type: 'single',
    options,
    correctKeys: [KEYS[correctIndex] ?? 'A'],
    marking: { correct: 4, wrong: -1 },
    translations: { hi: { stem: html(draft.stem.hi), options, solution: html(draft.solution) } },
  };
}

interface SubjectArgs {
  idPrefix: string;
  subject: string;
  testNo: number;
  singles: Template[];
  numericals: Template[];
  singleCount: number;
  numericalCount: number;
  /** Replaces the question at a position (counting from 0) with a ready-made one. */
  special?: Map<number, (number: number) => Question>;
  firstNumber: number;
}

/** The first variant of a template that has not been used in this paper yet, so no question repeats. */
function freshDraft(template: Template, start: number, seen: Set<string>): Draft {
  let draft = template(start);
  for (let step = 1; step <= 12 && seen.has(draft.stem.en); step += 1) draft = template(start + step);
  seen.add(draft.stem.en);
  return draft;
}

/** Single-correct questions first, then the numerical ones. Each template is used again with new numbers. */
export function buildSubject(args: SubjectArgs): { singles: Question[]; numericals: Question[] } {
  const { idPrefix, subject, testNo, singles, numericals, singleCount, numericalCount, special, firstNumber } = args;
  const seen = new Set<string>();

  const singleQuestions = Array.from({ length: singleCount }, (_, slot): Question => {
    const number = firstNumber + slot;
    const ready = special?.get(slot);
    if (ready) return ready(number);
    const template = pick(singles, slot);
    const variant = testNo + Math.floor(slot / singles.length);
    return buildQuestion({
      idPrefix,
      subject,
      number,
      seed: mix(testNo, slot, 1),
      draft: freshDraft(template, variant, seen),
      numerical: false,
    });
  });

  const numericalQuestions = Array.from({ length: numericalCount }, (_, slot): Question => {
    const template = pick(numericals, slot);
    return buildQuestion({
      idPrefix,
      subject,
      number: firstNumber + singleCount + slot,
      seed: mix(testNo, slot, 2),
      draft: freshDraft(template, testNo + slot, seen),
      numerical: true,
    });
  });

  return { singles: singleQuestions, numericals: numericalQuestions };
}

function svgDataUri(svg: string): string {
  return `data:image/svg+xml;utf8,${encodeURIComponent(svg)}`;
}

const satelliteFigure = svgDataUri(
  `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 250 130" width="250" height="130">` +
    `<rect width="250" height="130" fill="#ffffff"/>` +
    `<circle cx="125" cy="65" r="52" fill="none" stroke="#475569" stroke-width="1.5" stroke-dasharray="5 4"/>` +
    `<circle cx="125" cy="65" r="22" fill="#EEF2FF" stroke="#4338CA" stroke-width="2"/>` +
    `<text x="125" y="70" text-anchor="middle" font-size="15" font-style="italic" font-family="serif" fill="#0F172A">M</text>` +
    `<line x1="125" y1="65" x2="162" y2="28" stroke="#475569" stroke-width="1.5"/>` +
    `<text x="150" y="58" font-size="14" font-style="italic" font-family="serif" fill="#0F172A">r</text>` +
    `<rect x="158" y="20" width="14" height="14" rx="3" transform="rotate(-45 165 27)" fill="#4F46E5"/>` +
    `<text x="180" y="24" font-size="14" font-style="italic" font-family="serif" fill="#0F172A">m</text>` +
    `</svg>`,
);

/** The satellite question from the design, with its figure. It sits at Q14. */
function satelliteQuestion(idPrefix: string): (number: number) => Question {
  return (number) => {
    const opt = (key: string, latex: string): QuestionOption => ({ key, text: html(`<span data-latex="${latex}"></span>`) });
    const options = [
      opt('A', '-\\dfrac{GMm}{r}'),
      opt('B', '-\\dfrac{GMm}{2r}'),
      opt('C', '+\\dfrac{GMm}{2r}'),
      opt('D', '+\\dfrac{GMm}{r}'),
    ];
    return {
      id: `${idPrefix}-${String(number).padStart(2, '0')}`,
      exam: 'jee',
      subject: 'Physics',
      topic: 'Gravitation',
      type: 'single',
      difficulty: 'medium',
      stem: html(
        'A satellite of mass <span data-latex="m"></span> revolves around the Earth of mass <span data-latex="M"></span> in a circular orbit of radius <span data-latex="r"></span>. Its total mechanical energy is:',
      ),
      options,
      correctKeys: ['B'],
      solution: html('KE = GMm / 2r and PE = −GMm / r, so the total energy is −GMm / 2r.'),
      marking: { correct: 4, wrong: -1 },
      status: 'published',
      usedInTests: 1,
      updatedAt: '2026-11-20',
      createdBy: 'Rajesh Kulkarni',
      figure: { src: satelliteFigure, alt: 'Satellite of mass m in a circular orbit of radius r around the Earth of mass M', caption: 'Fig. 14.1' },
      translations: {
        hi: {
          stem: html(
            '<span data-latex="M"></span> द्रव्यमान की पृथ्वी के चारों ओर <span data-latex="r"></span> त्रिज्या की वृत्ताकार कक्षा में <span data-latex="m"></span> द्रव्यमान का एक उपग्रह परिक्रमा करता है। उसकी कुल यांत्रिक ऊर्जा है:',
          ),
          options,
          solution: html('KE = GMm / 2r और PE = −GMm / r, इसलिए कुल ऊर्जा −GMm / 2r है।'),
        },
      },
    };
  };
}

/**
 * A full JEE Main paper: 25 questions each in Physics, Chemistry and Mathematics,
 * 20 single-correct and 5 numerical in every subject, 4 marks each, 300 in all.
 * Questions come from templates, so each full test has its own numbers.
 */
export function buildJeeMainPaper(testId: string, testNo: number): Paper {
  const tag = `JM${String(testNo).padStart(2, '0')}`;

  const physicsSpecial = new Map<number, (number: number) => Question>([[13, satelliteQuestion(`${tag}-P`)]]);
  const physics = buildSubject({
    idPrefix: `${tag}-P`,
    subject: 'Physics',
    testNo,
    singles: physicsSingle,
    numericals: physicsNumerical,
    singleCount: 20,
    numericalCount: 5,
    special: physicsSpecial,
    firstNumber: 1,
  });
  const chemistry = buildSubject({
    idPrefix: `${tag}-C`,
    subject: 'Chemistry',
    testNo,
    singles: chemistrySingle,
    numericals: chemistryNumerical,
    singleCount: 20,
    numericalCount: 5,
    firstNumber: 26,
  });
  const maths = buildSubject({
    idPrefix: `${tag}-M`,
    subject: 'Mathematics',
    testNo,
    singles: mathsSingle,
    numericals: mathsNumerical,
    singleCount: 20,
    numericalCount: 5,
    firstNumber: 51,
  });

  const blocks = [
    { id: 'physics', name: 'Physics', list: [...physics.singles, ...physics.numericals] },
    { id: 'chemistry', name: 'Chemistry', list: [...chemistry.singles, ...chemistry.numericals] },
    { id: 'mathematics', name: 'Mathematics', list: [...maths.singles, ...maths.numericals] },
  ];

  return {
    testId,
    sections: blocks.map((block) => ({ id: block.id, name: block.name, questionIds: block.list.map((question) => question.id) })),
    questions: blocks.flatMap((block) => block.list),
    passages: [],
    marking: [
      { type: 'single', correct: 4, wrong: -1 },
      { type: 'numerical', correct: 4, wrong: 0 },
    ],
    languages: ['en', 'hi'],
  };
}

/** A chapter test built from the chemistry templates: 24 single-correct and 6 numerical, 120 marks. */
export function buildChemistryChapterPaper(testId: string, testNo: number): Paper {
  const tag = `CH${String(testNo).padStart(2, '0')}`;
  const block = buildSubject({
    idPrefix: `${tag}-C`,
    subject: 'Chemistry',
    testNo,
    singles: chemistrySingle,
    numericals: chemistryNumerical,
    singleCount: 24,
    numericalCount: 6,
    firstNumber: 1,
  });
  return {
    testId,
    sections: [
      { id: 'section-a', name: 'Section A', questionIds: block.singles.map((question) => question.id) },
      { id: 'section-b', name: 'Section B', questionIds: block.numericals.map((question) => question.id) },
    ],
    questions: [...block.singles, ...block.numericals],
    passages: [],
    marking: [
      { type: 'single', correct: 4, wrong: -1 },
      { type: 'numerical', correct: 4, wrong: 0 },
    ],
    languages: ['en', 'hi'],
  };
}
