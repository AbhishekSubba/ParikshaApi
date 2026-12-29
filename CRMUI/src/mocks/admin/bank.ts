import { STORAGE_KEYS } from '@/config/constants';
import { readJson, writeJson } from '@/lib/storage';
import type {
  BulkQuestionRequest,
  BulkQuestionResult,
  Difficulty,
  ExamFamily,
  Id,
  MarkingScheme,
  QuestionBankPage,
  QuestionDetail,
  QuestionInput,
  QuestionListItem,
  QuestionQuery,
  QuestionStatus,
  SaveQuestionRequest,
} from '@/types';
import { html, mix, pick, tex } from '../papers/helpers';
import { plainText } from '../text';
import { generate, subjectsByExam } from './content';
import { daysFromToday, todayIst } from './dates';

/** Questions in the bank when the demo starts: 2,418, as on the design board. */
const TOTAL = 2418;
const NEWEST_GENERATED_ID = 13000;
/** Chosen so the demo starts with 1,962 published questions and 456 drafts, as on the design board. */
const DRAFT_PERMILLE = 187;
const DRAFT_TARGET = 456;

const markingFor: Record<ExamFamily, Record<'single' | 'multiple' | 'numerical', MarkingScheme>> = {
  jee: { single: { correct: 4, wrong: -1 }, multiple: { correct: 4, wrong: -2 }, numerical: { correct: 4, wrong: 0 } },
  neet: { single: { correct: 4, wrong: -1 }, multiple: { correct: 4, wrong: -1 }, numerical: { correct: 4, wrong: 0 } },
  upsc: { single: { correct: 2, wrong: -0.67 }, multiple: { correct: 2, wrong: -0.67 }, numerical: { correct: 2, wrong: 0 } },
  ssc: { single: { correct: 2, wrong: -0.5 }, multiple: { correct: 2, wrong: -0.5 }, numerical: { correct: 2, wrong: 0 } },
  banking: { single: { correct: 1, wrong: -0.25 }, multiple: { correct: 1, wrong: -0.25 }, numerical: { correct: 1, wrong: 0 } },
};

export function markingOf(exam: ExamFamily, type: QuestionInput['type']): MarkingScheme {
  return markingFor[exam][type === 'passage' ? 'single' : type];
}

const authors: Record<ExamFamily, string[]> = {
  jee: ['Rajesh Kulkarni', 'Anita Choudhury'],
  neet: ['Dr. Meenal Shah', 'Dr. Suresh Rao'],
  upsc: ['Vikram Bhatt'],
  ssc: ['Imran Qureshi'],
  banking: ['Imran Qureshi'],
};

// ------------------------------------------------------------------ The questions the design shows

function seedQuestion(
  id: Id,
  daysAgo: number,
  exam: ExamFamily,
  input: Omit<QuestionInput, 'exam' | 'marking'> & { marking?: MarkingScheme },
  usedInTests: number,
  createdBy: string,
): QuestionDetail {
  return {
    id,
    exam,
    ...input,
    marking: input.marking ?? markingOf(exam, input.type),
    status: 'published',
    usedInTests,
    updatedAt: daysFromToday(-daysAgo),
    createdBy,
  };
}

const option = (key: string, text: string): { key: string; text: { html: string } } => ({ key, text: html(text) });

const comprehension = {
  title: 'Passage: village libraries',
  body: html(
    '<p>In many small towns, a library is the only quiet place where a student can study after school. When one such library in a district of Maharashtra extended its opening hours to nine in the evening, the number of regular readers doubled within a year. The librarian noted that most of the new readers were not borrowing books. They came to sit, read their own notes and prepare for examinations.</p>',
  ),
};

function seedQuestions(): QuestionDetail[] {
  return [
    seedQuestion(
      'Q-10482',
      4,
      'jee',
      {
        subject: 'Physics',
        topic: 'Gravitation',
        type: 'single',
        difficulty: 'medium',
        stem: html(`A satellite of mass ${tex('m')} revolves around the Earth of mass ${tex('M')} in a circular orbit of radius ${tex('r')}. Its total mechanical energy is:`),
        options: [option('A', tex('\\frac{GMm}{r}')), option('B', tex('-\\frac{GMm}{2r}')), option('C', tex('\\frac{GMm}{2r}')), option('D', tex('-\\frac{GMm}{r}'))],
        correctKeys: ['B'],
        solution: html(`The kinetic energy is ${tex('\\frac{GMm}{2r}')} and the potential energy is ${tex('-\\frac{GMm}{r}')}. Adding them gives the total energy ${tex('-\\frac{GMm}{2r}')}, so the answer is option B.`),
      },
      6,
      'Rajesh Kulkarni',
    ),
    seedQuestion(
      'Q-10483',
      4,
      'jee',
      {
        subject: 'Physics',
        topic: 'Electrostatics',
        type: 'multiple',
        difficulty: 'hard',
        stem: html('A conducting sphere of radius R carries a charge Q. Which of the following statements is/are correct?'),
        options: [
          option('A', 'The electric field inside the sphere is zero.'),
          option('B', 'The potential is the same at every point of the sphere.'),
          option('C', 'The charge sits on the outer surface.'),
          option('D', 'The electric field just outside the surface is zero.'),
        ],
        correctKeys: ['A', 'B', 'C'],
        solution: html('In electrostatic equilibrium the field inside a conductor is zero, the whole conductor is at one potential and the charge stays on the outer surface. The field just outside is not zero.'),
      },
      4,
      'Rajesh Kulkarni',
    ),
    seedQuestion(
      'Q-10484',
      4,
      'jee',
      {
        subject: 'Physics',
        topic: 'Modern physics',
        type: 'numerical',
        difficulty: 'medium',
        stem: html(`The de Broglie wavelength of an electron accelerated from rest through 150 V is ${tex('N \\times 10^{-11}')} m. Find N.`),
        options: [],
        correctKeys: [],
        numericAnswer: { value: 10, tolerance: 0.1 },
        solution: html(`For an electron, ${tex('\\lambda = \\frac{12.27}{\\sqrt{V}}')} Å. With V = 150 this is about 1.0 Å, which is ${tex('10 \\times 10^{-11}')} m. So N = 10.`),
        marking: { correct: 4, wrong: -1 },
      },
      3,
      'Rajesh Kulkarni',
    ),
    seedQuestion(
      'Q-10501',
      5,
      'neet',
      {
        subject: 'Chemistry',
        topic: 'Organic: reaction intermediates',
        type: 'single',
        difficulty: 'easy',
        stem: html('Which of the following carbocations is the most stable?'),
        options: [option('A', 'CH₃⁺'), option('B', 'CH₃CH₂⁺'), option('C', '(CH₃)₂CH⁺'), option('D', '(CH₃)₃C⁺')],
        correctKeys: ['D'],
        solution: html('A tertiary carbocation has three alkyl groups that push electron density towards the positive carbon, by induction and hyperconjugation. That makes (CH₃)₃C⁺ the most stable.'),
      },
      9,
      'Dr. Meenal Shah',
    ),
    seedQuestion(
      'Q-10517',
      7,
      'jee',
      {
        subject: 'Mathematics',
        topic: 'Calculus',
        type: 'single',
        difficulty: 'medium',
        stem: html(`Evaluate ${tex('\\int_0^{\\pi} x \\sin x \\, dx')}.`),
        options: [option('A', tex('0')), option('B', tex('\\frac{\\pi}{2}')), option('C', tex('\\pi')), option('D', tex('2\\pi'))],
        correctKeys: ['C'],
        solution: html(`By parts, ${tex('\\int x \\sin x \\, dx = -x\\cos x + \\sin x')}. Between 0 and π this is ${tex('\\pi')}.`),
      },
      5,
      'Anita Choudhury',
    ),
    seedQuestion(
      'Q-10533',
      8,
      'upsc',
      {
        subject: 'Polity',
        topic: 'Fundamental rights',
        type: 'single',
        difficulty: 'easy',
        stem: html('Article 21 of the Constitution of India guarantees which of the following?'),
        options: [option('A', 'Equality before law'), option('B', 'Protection of life and personal liberty'), option('C', 'Freedom of religion'), option('D', 'The right to property')],
        correctKeys: ['B'],
        solution: html('Article 21 says that no person shall be deprived of life or personal liberty except by procedure established by law.'),
      },
      12,
      'Vikram Bhatt',
    ),
    seedQuestion(
      'Q-10560',
      10,
      'ssc',
      {
        subject: 'Quantitative aptitude',
        topic: 'Time, speed and distance',
        type: 'single',
        difficulty: 'easy',
        stem: html('A train 150 m long passes a pole in 15 seconds. How long will it take to cross a 250 m platform?'),
        options: [option('A', '30 seconds'), option('B', '35 seconds'), option('C', '40 seconds'), option('D', '45 seconds')],
        correctKeys: ['C'],
        solution: html('The speed is 150 ÷ 15 = 10 m/s. The train covers 150 + 250 = 400 m, which takes 40 seconds.'),
      },
      8,
      'Imran Qureshi',
    ),
    seedQuestion(
      'Q-10588',
      12,
      'banking',
      {
        subject: 'English',
        topic: 'Vocabulary',
        type: 'single',
        difficulty: 'easy',
        stem: html('Choose the word most nearly opposite in meaning to “candid”.'),
        options: [option('A', 'frank'), option('B', 'honest'), option('C', 'guarded'), option('D', 'open')],
        correctKeys: ['C'],
        solution: html('“Candid” means open and honest. The opposite is “guarded”, which means careful not to say too much.'),
      },
      7,
      'Imran Qureshi',
    ),
    seedQuestion(
      'Q-10590',
      13,
      'banking',
      {
        subject: 'English',
        topic: 'Reading comprehension',
        type: 'passage',
        difficulty: 'medium',
        stem: html('According to the passage, what did most of the new readers do at the library?'),
        options: [option('A', 'Borrow books to take home'), option('B', 'Sit and study their own notes'), option('C', 'Attend evening classes'), option('D', 'Volunteer as librarians')],
        correctKeys: ['B'],
        passage: comprehension,
        solution: html('The passage says most of the new readers did not borrow books. They came to sit, read their own notes and prepare for examinations.'),
      },
      2,
      'Imran Qureshi',
    ),
    seedQuestion(
      'Q-10591',
      13,
      'banking',
      {
        subject: 'English',
        topic: 'Reading comprehension',
        type: 'passage',
        difficulty: 'easy',
        stem: html('What happened after the library extended its opening hours?'),
        options: [option('A', 'The number of regular readers doubled'), option('B', 'Fewer books were borrowed'), option('C', 'The library closed on Sundays'), option('D', 'The librarian left the town')],
        correctKeys: ['A'],
        passage: comprehension,
        solution: html('The passage says the number of regular readers doubled within a year.'),
      },
      2,
      'Imran Qureshi',
    ),
  ];
}

// ------------------------------------------------------------------ The rest of the bank

const examWeights: ExamFamily[] = [
  ...Array<ExamFamily>(19).fill('jee'),
  ...Array<ExamFamily>(12).fill('neet'),
  ...Array<ExamFamily>(7).fill('upsc'),
  ...Array<ExamFamily>(7).fill('ssc'),
  ...Array<ExamFamily>(5).fill('banking'),
];
const difficulties: Difficulty[] = ['easy', 'medium', 'medium', 'hard'];

function generated(index: number): QuestionDetail {
  const exam = pick(examWeights, mix(index, 1));
  const subject = pick(subjectsByExam[exam], mix(index, 2));
  const raw = generate(exam, subject, index);
  const isDraft = mix(index, 17) % 1000 < DRAFT_PERMILLE;
  const status: QuestionStatus = isDraft ? 'draft' : 'published';
  return {
    id: `Q-${NEWEST_GENERATED_ID - index}`,
    exam,
    subject: raw.subject,
    topic: raw.topic,
    type: raw.type,
    difficulty: pick(difficulties, mix(index, 5)),
    stem: html(raw.stem),
    options: raw.options.map((text, i) => ({ key: ['A', 'B', 'C', 'D'][i] ?? 'A', text: html(text) })),
    correctKeys: raw.correctKeys,
    ...(raw.numeric ? { numericAnswer: raw.numeric } : {}),
    solution: html(raw.solution),
    marking: markingOf(exam, raw.type),
    status,
    usedInTests: isDraft ? 0 : mix(index, 9) % 13,
    updatedAt: daysFromToday(-(16 + Math.floor(index / 6))),
    createdBy: pick(authors[exam], mix(index, 4)),
  };
}

// ------------------------------------------------------------------ Changes made in this browser

interface Overlay {
  created: QuestionDetail[];
  edited: Record<Id, QuestionDetail>;
}

let base: QuestionDetail[] | undefined;
let overlay: Overlay | undefined;

function baseBank(): QuestionDetail[] {
  if (!base) {
    const seeds = seedQuestions();
    const list = [...seeds, ...Array.from({ length: TOTAL - seeds.length }, (_, index) => generated(index))];
    // Nudge the last few questions so the counts match the design exactly.
    let missing = DRAFT_TARGET - list.filter((question) => question.status === 'draft').length;
    for (let i = list.length - 1; i >= 0 && missing > 0; i -= 1) {
      const question = list[i];
      if (question && question.status === 'published') {
        list[i] = { ...question, status: 'draft', usedInTests: 0 };
        missing -= 1;
      }
    }
    base = list;
  }
  return base;
}

/** The questions the demo starts with, before any change made in this browser. */
export function originalQuestions(): QuestionDetail[] {
  return baseBank();
}

function overlayNow(): Overlay {
  overlay ??= readJson<Overlay>(STORAGE_KEYS.mockBank, { created: [], edited: {} });
  return overlay;
}

function saveOverlay(): void {
  writeJson(STORAGE_KEYS.mockBank, overlayNow());
}

/** Every question, with this browser's changes applied. New questions come first. */
export function allQuestions(): QuestionDetail[] {
  const { created, edited } = overlayNow();
  return [...created, ...baseBank()].map((question) => edited[question.id] ?? question);
}

export function findQuestion(id: Id): QuestionDetail | undefined {
  return allQuestions().find((question) => question.id === id);
}

export function toListItem(question: QuestionDetail): QuestionListItem {
  const text = plainText(question.stem.html);
  return {
    id: question.id,
    stemPreview: text.length > 150 ? `${text.slice(0, 147)}…` : text,
    exam: question.exam,
    subject: question.subject,
    topic: question.topic,
    type: question.type,
    difficulty: question.difficulty,
    marking: question.marking,
    usedInTests: question.usedInTests,
    updatedAt: question.updatedAt,
    status: question.status,
  };
}

function matches(question: QuestionDetail, query: QuestionQuery, needle: string): boolean {
  if (query.exam && question.exam !== query.exam) return false;
  if (query.subject && question.subject !== query.subject) return false;
  if (query.topic && question.topic !== query.topic) return false;
  if (query.type && question.type !== query.type) return false;
  if (query.difficulty && question.difficulty !== query.difficulty) return false;
  if (query.status && question.status !== query.status) return false;
  if (needle.length === 0) return true;
  return question.id.toLowerCase().includes(needle) || plainText(question.stem.html).toLowerCase().includes(needle);
}

export function listQuestions(query: QuestionQuery): QuestionBankPage {
  const everything = allQuestions();
  const needle = (query.search ?? '').trim().toLowerCase();
  const found = everything.filter((question) => matches(question, query, needle));
  const pageSize = query.pageSize ?? 10;
  const page = Math.max(1, query.page ?? 1);
  const start = (page - 1) * pageSize;

  const count = (status: QuestionStatus): number => everything.filter((question) => question.status === status).length;
  return {
    items: found.slice(start, start + pageSize).map(toListItem),
    total: found.length,
    page,
    pageSize,
    counts: { total: everything.length, published: count('published'), draft: count('draft'), inReview: count('in-review'), archived: count('archived') },
  };
}

/** For the test builder and the picker: every matching question, not one page. */
export function questionsMatching(query: QuestionQuery): QuestionListItem[] {
  const needle = (query.search ?? '').trim().toLowerCase();
  return allQuestions()
    .filter((question) => matches(question, query, needle))
    .map(toListItem);
}

export function saveQuestion(id: Id | null, request: SaveQuestionRequest, author: string): QuestionDetail {
  const state = overlayNow();
  const existing = id ? findQuestion(id) : undefined;
  const saved: QuestionDetail = {
    ...request.question,
    id: existing?.id ?? `Q-${NEWEST_GENERATED_ID + 1 + state.created.length}`,
    status: request.status,
    usedInTests: existing?.usedInTests ?? 0,
    updatedAt: todayIst(),
    createdBy: existing?.createdBy ?? author,
  };
  if (existing) state.edited[saved.id] = saved;
  else state.created = [saved, ...state.created];
  saveOverlay();
  return saved;
}

/** Adds questions that came from an import, as drafts. */
export function addDrafts(inputs: QuestionInput[], author: string): number {
  const state = overlayNow();
  const start = NEWEST_GENERATED_ID + 1 + state.created.length;
  const created = inputs.map<QuestionDetail>((input, index) => ({
    ...input,
    id: `Q-${start + index}`,
    status: 'draft',
    usedInTests: 0,
    updatedAt: todayIst(),
    createdBy: author,
  }));
  state.created = [...created.reverse(), ...state.created];
  saveOverlay();
  return created.length;
}

export function bulkAction(request: BulkQuestionRequest, author: string): BulkQuestionResult {
  const state = overlayNow();
  let affected = 0;
  for (const id of request.ids) {
    const question = findQuestion(id);
    if (!question) continue;
    affected += 1;
    if (request.action === 'archive') {
      state.edited[id] = { ...question, status: 'archived', updatedAt: todayIst() };
    } else if (request.action === 'change-topic') {
      state.edited[id] = { ...question, subject: request.subject ?? question.subject, topic: request.topic ?? question.topic, updatedAt: todayIst() };
    } else {
      const copyId = `Q-${NEWEST_GENERATED_ID + 1 + state.created.length}`;
      state.created = [{ ...question, id: copyId, status: 'draft', usedInTests: 0, updatedAt: todayIst(), createdBy: author }, ...state.created];
    }
  }
  saveOverlay();
  return { affected };
}

/** Clears this browser's changes. Used by tests of the mock. */
export function resetBank(): void {
  overlay = { created: [], edited: {} };
  saveOverlay();
}
