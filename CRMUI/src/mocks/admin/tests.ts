import { ApiError } from '@/api/errors';
import { getExamPreset } from '@/config/exams';
import {
  marksForQuestions,
  neededQuestions,
  sectionAccepts,
  sectionsFromPreset,
  testBlockers,
  type TestBlocker,
} from '@/lib/testRules';
import type {
  AddQuestionsToTestResult,
  AdminTestRow,
  BuilderSection,
  ExamFamily,
  ExamId,
  Id,
  IsoDate,
  MyTestSubjects,
  Paged,
  PublishTestRequest,
  QuestionListItem,
  QuestionType,
  ReviewStatus,
  TestDetail,
  TestDraft,
  TestListQuery,
  TestRules,
  TestStatus,
  User,
} from '@/types';
import { isAdmin } from '@/lib/permissions';
import { teacherSubjects } from '../crm/staff';
import { istAt } from '../dates';
import { deletedIds } from '../deleted';
import { mix } from '../papers/helpers';
import { allQuestions, originalQuestions, toListItem } from './bank';
import { daysFromToday } from './dates';
import { findAdminSeries } from './seriesStore';
import { overlay, persist, type TestRecord } from './store';

const pad = (n: number): string => String(n).padStart(2, '0');

export const defaultRules: TestRules = {
  shuffleQuestions: true,
  shuffleOptions: true,
  warnOnTabSwitch: true,
  tabSwitchLimit: 3,
  showAnswersAfterTest: true,
  allowPause: false,
};

const authors: Record<ExamFamily, string[]> = {
  jee: ['Rajesh Kulkarni', 'Anita Choudhury'],
  neet: ['Dr. Meenal Shah', 'Dr. Suresh Rao'],
  upsc: ['Vikram Bhatt'],
  ssc: ['Imran Qureshi'],
  banking: ['Imran Qureshi'],
};

// ------------------------------------------------------------------ Which questions go in a section

type SlotType = 'single' | 'multiple' | 'numerical';

/** How many questions of each type a section of this exam takes. */
function typePlan(exam: ExamId, count: number): { type: SlotType; count: number }[] {
  if (exam === 'jee-main') return [{ type: 'single', count: count - 5 }, { type: 'numerical', count: 5 }];
  if (exam === 'jee-advanced') {
    const third = Math.floor(count / 3);
    return [{ type: 'single', count: count - 2 * third }, { type: 'multiple', count: third }, { type: 'numerical', count: third }];
  }
  return [{ type: 'single', count }];
}

interface PoolEntry {
  id: Id;
  subject: string;
  topic: string;
  type: QuestionType;
}

const pools = new Map<string, PoolEntry[]>();

/** Published questions the demo starts with, for one exam family and question type. */
function poolFor(family: ExamFamily, type: SlotType): PoolEntry[] {
  const key = `${family}:${type}`;
  const cached = pools.get(key);
  if (cached) return cached;
  const entries = originalQuestions()
    .filter((question) => question.status === 'published' && question.exam === family && question.type === type)
    .map(({ id, subject, topic, type: kind }) => ({ id, subject, topic, type: kind }));
  pools.set(key, entries);
  return entries;
}

function take(entries: PoolEntry[], count: number, seed: number, taken: Set<Id>): Id[] {
  const chosen: Id[] = [];
  if (entries.length === 0) return chosen;
  const start = seed % entries.length;
  for (let i = 0; i < entries.length && chosen.length < count; i += 1) {
    const entry = entries[(start + i) % entries.length];
    if (entry && !taken.has(entry.id)) {
      taken.add(entry.id);
      chosen.push(entry.id);
    }
  }
  return chosen;
}

/** Fills a section with published questions. "fill" is how many to put in, for a test that is not finished. */
function fillSection(exam: ExamId, section: BuilderSection, testNumber: number, sectionIndex: number, fill: number, topic?: string): Id[] {
  const family = getExamPreset(exam).family;
  const ids: Id[] = [];
  const taken = new Set<Id>();
  let remaining = fill;
  for (const [slotIndex, slot] of typePlan(exam, section.questionCount).entries()) {
    const wanted = Math.min(slot.count, remaining);
    if (wanted <= 0) continue;
    const all = poolFor(family, slot.type).filter((entry) => sectionAccepts(section.subject, entry.subject));
    const onTopic = topic ? all.filter((entry) => entry.topic === topic) : [];
    const first = take(onTopic, wanted, 0, taken);
    const rest = take(all, wanted - first.length, mix(testNumber, sectionIndex, slotIndex), taken);
    ids.push(...first, ...rest);
    remaining -= first.length + rest.length;
  }
  return ids;
}

// ------------------------------------------------------------------ The tests the demo starts with

interface Plan {
  prefix: string;
  seriesId: Id;
  exam: ExamId;
  name: (n: number) => string;
  total: number;
  /** The test that is open right now, when there is one. */
  liveNumber?: number;
  /** The first test that has not opened. Everything before it has ended. */
  nextNumber: number;
  nextInDays: number;
  hour: number;
  cadenceDays: number;
  /** Students registered for the first test that has not opened. */
  registered: number;
  /** Tests that are still drafts, and how many questions each section has so far. */
  drafts?: Record<number, { fill: number[]; updatedBy: string; updatedDaysAgo: number; undated?: boolean; review?: ReviewStatus }>;
}

const plans: Plan[] = [
  {
    prefix: 'jm',
    seriesId: 'ser-jee-main-2027',
    exam: 'jee-main',
    name: (n) => `JEE Main 2027 · Full Test ${pad(n)}`,
    total: 25,
    nextNumber: 8,
    nextInDays: 4,
    hour: 9,
    cadenceDays: 7,
    registered: 5210,
    drafts: {
      // Mathematics is three numerical questions short, as on the design board.
      9: { fill: [25, 25, 22], updatedBy: 'Rajesh Kulkarni', updatedDaysAgo: 0 },
      10: { fill: [25, 14, 0], updatedBy: 'Anita Choudhury', updatedDaysAgo: 1 },
      // Complete, and waiting for an admin to check it.
      11: { fill: [25, 25, 25], updatedBy: 'Rajesh Kulkarni', updatedDaysAgo: 0, review: 'submitted' },
    },
  },
  {
    prefix: 'ja',
    seriesId: 'ser-jee-advanced-2027',
    exam: 'jee-advanced',
    name: (n) => `JEE Advanced 2027 · Full Test ${pad(n)}`,
    total: 12,
    nextNumber: 1,
    nextInDays: 32,
    hour: 9,
    cadenceDays: 7,
    registered: 590,
  },
  {
    prefix: 'nt',
    seriesId: 'ser-neet-ug-2027',
    exam: 'neet-ug',
    name: (n) => `NEET UG 2027 · Full Test ${pad(n)}`,
    total: 30,
    nextNumber: 5,
    nextInDays: 3,
    hour: 14,
    cadenceDays: 7,
    registered: 4380,
  },
  {
    prefix: 'up',
    seriesId: 'ser-upsc-prelims-2027',
    exam: 'upsc-prelims',
    name: (n) => `UPSC Prelims 2027 · GS Paper 1, Test ${pad(n)}`,
    total: 20,
    liveNumber: 9,
    nextNumber: 10,
    nextInDays: 4,
    hour: 10,
    cadenceDays: 7,
    registered: 1208,
  },
  {
    prefix: 'sc',
    seriesId: 'ser-ssc-cgl-tier-1',
    exam: 'ssc-cgl',
    name: (n) => `SSC CGL Tier 1 · Mock ${pad(n)}`,
    total: 40,
    nextNumber: 12,
    nextInDays: 2,
    hour: 18,
    cadenceDays: 3,
    registered: 2964,
    drafts: { 13: { fill: [25, 15, 8, 0], updatedBy: 'Imran Qureshi', updatedDaysAgo: 3, undated: true } },
  },
  {
    prefix: 'bp',
    seriesId: 'ser-bank-po-clerk',
    exam: 'bank-po',
    name: (n) => `Bank PO Prelims · Mock ${pad(n)}`,
    total: 35,
    nextNumber: 4,
    nextInDays: 3,
    hour: 18,
    cadenceDays: 4,
    registered: 1975,
  },
];

/** Registered students, to the nearest ten, so the numbers look counted and not computed. */
function registeredFor(plan: Plan, n: number, status: TestStatus): number {
  if (status === 'draft') return 0;
  if (n === plan.nextNumber || n === plan.liveNumber) return plan.registered;
  // The paper held on 29 November has 5,640 registered on the analytics board.
  if (plan.prefix === 'jm' && n === 7) return 5640;
  const wobble = (mix(n, plan.registered) % 240) - 120;
  const base = status === 'ended' ? plan.registered * 1.06 : plan.registered - Math.min(n - plan.nextNumber, 12) * 18;
  return Math.max(120, Math.round((base + wobble) / 10) * 10);
}

function draftOf(plan: Plan, n: number): TestDraft {
  const preset = getExamPreset(plan.exam);
  const id = testId(plan, n);
  const sections = sectionsFromPreset(plan.exam, id).map((section, index) => {
    const planned = plan.drafts?.[n]?.fill[index];
    const fill = planned ?? section.questionCount;
    return { ...section, questionIds: fillSection(plan.exam, section, n, index, fill) };
  });
  const isLive = n === plan.liveNumber;
  const day = isLive ? 0 : (n - plan.nextNumber) * plan.cadenceDays + plan.nextInDays;
  return {
    name: plan.name(n),
    seriesId: plan.seriesId,
    exam: plan.exam,
    opensAt: plan.drafts?.[n]?.undated ? null : isLive ? istAt(0, 11, 30) : istAt(day, plan.hour),
    durationMinutes: preset.durationMinutes,
    languages: preset.languages,
    timingMode: preset.timingMode,
    sections,
    rules: defaultRules,
  };
}

function testId(plan: Plan, n: number): Id {
  const letter = plan.prefix === 'sc' || plan.prefix === 'bp' ? 'm' : 't';
  return `${plan.prefix}-${letter}${pad(n)}`;
}

/** Tests that are not full papers: one chapter or one section, held at the weekend. */
interface Extra {
  id: Id;
  name: string;
  seriesId: Id;
  exam: ExamId;
  /** Index of the exam pattern section the questions come from. */
  sectionIndex: number;
  topic?: string;
  inDays: number;
  hour: number;
  durationMinutes: number;
  questionCount: number;
  registered: number;
  updatedBy: string;
}

const extras: Extra[] = [
  { id: 'jm-c07', name: 'JEE Main 2027 · Chapter test: Laws of Motion', seriesId: 'ser-jee-main-2027', exam: 'jee-main', sectionIndex: 0, topic: 'Laws of Motion', inDays: 5, hour: 16, durationMinutes: 45, questionCount: 25, registered: 2340, updatedBy: 'Rajesh Kulkarni' },
  { id: 'jm-c12', name: 'JEE Main 2027 · Chapter test: Redox Reactions', seriesId: 'ser-jee-main-2027', exam: 'jee-main', sectionIndex: 1, topic: 'Redox Reactions', inDays: 6, hour: 16, durationMinutes: 45, questionCount: 25, registered: 2210, updatedBy: 'Anita Choudhury' },
  { id: 'jm-c18', name: 'JEE Main 2027 · Chapter test: Definite Integrals', seriesId: 'ser-jee-main-2027', exam: 'jee-main', sectionIndex: 2, topic: 'Definite Integrals', inDays: 6, hour: 18, durationMinutes: 45, questionCount: 25, registered: 2090, updatedBy: 'Anita Choudhury' },
  { id: 'nt-c22', name: 'NEET UG 2027 · Chapter test: Human Reproduction', seriesId: 'ser-neet-ug-2027', exam: 'neet-ug', sectionIndex: 3, topic: 'Human Reproduction', inDays: 5, hour: 17, durationMinutes: 45, questionCount: 45, registered: 1860, updatedBy: 'Dr. Meenal Shah' },
  { id: 'nt-c23', name: 'NEET UG 2027 · Chapter test: Photosynthesis', seriesId: 'ser-neet-ug-2027', exam: 'neet-ug', sectionIndex: 2, topic: 'Photosynthesis', inDays: 6, hour: 17, durationMinutes: 45, questionCount: 45, registered: 1790, updatedBy: 'Dr. Meenal Shah' },
  { id: 'nt-c24', name: 'NEET UG 2027 · Chapter test: Current Electricity', seriesId: 'ser-neet-ug-2027', exam: 'neet-ug', sectionIndex: 0, topic: 'Current Electricity', inDays: 6, hour: 19, durationMinutes: 45, questionCount: 45, registered: 1710, updatedBy: 'Dr. Suresh Rao' },
  { id: 'sc-s14', name: 'SSC CGL Tier 1 · Sectional: Quantitative Aptitude', seriesId: 'ser-ssc-cgl-tier-1', exam: 'ssc-cgl', sectionIndex: 2, inDays: 5, hour: 19, durationMinutes: 20, questionCount: 25, registered: 1280, updatedBy: 'Imran Qureshi' },
  { id: 'sc-s15', name: 'SSC CGL Tier 1 · Sectional: English Comprehension', seriesId: 'ser-ssc-cgl-tier-1', exam: 'ssc-cgl', sectionIndex: 3, inDays: 6, hour: 11, durationMinutes: 20, questionCount: 25, registered: 1140, updatedBy: 'Imran Qureshi' },
];

function recordsFromPlan(plan: Plan): TestRecord[] {
  return Array.from({ length: plan.total }, (_, index) => {
    const n = index + 1;
    const draftInfo = plan.drafts?.[n];
    const status: TestStatus = draftInfo ? 'draft' : n === plan.liveNumber ? 'live' : n < plan.nextNumber ? 'ended' : 'scheduled';
    const author = draftInfo?.updatedBy ?? authors[getExamPreset(plan.exam).family][n % authors[getExamPreset(plan.exam).family].length] ?? 'Neha Verma';
    const draft = draftOf(plan, n);
    const opens = draft.opensAt ?? istAt(0, 9);
    const updatedAt: IsoDate = draftInfo
      ? daysFromToday(-draftInfo.updatedDaysAgo)
      : status === 'ended'
        ? opens.slice(0, 10)
        : daysFromToday(-(1 + (mix(n, 3) % 9)));
    return { id: testId(plan, n), status, registered: registeredFor(plan, n, status), updatedBy: author, updatedAt, draft, ...(draftInfo?.review ? { review: draftInfo.review } : {}) };
  });
}

function recordsFromExtras(): TestRecord[] {
  return extras.map((extra, index) => {
    const preset = getExamPreset(extra.exam);
    const presetSection = sectionsFromPreset(extra.exam, extra.id)[extra.sectionIndex];
    if (!presetSection) throw new Error(`Missing exam section for ${extra.id}`);
    const section: BuilderSection = { ...presetSection, questionCount: extra.questionCount };
    const draft: TestDraft = {
      name: extra.name,
      seriesId: extra.seriesId,
      exam: extra.exam,
      opensAt: istAt(extra.inDays, extra.hour),
      durationMinutes: extra.durationMinutes,
      languages: preset.languages,
      timingMode: 'overall',
      sections: [{ ...section, questionIds: fillSection(extra.exam, section, 100 + index, 0, extra.questionCount, extra.topic) }],
      rules: defaultRules,
    };
    return { id: extra.id, status: 'scheduled', registered: extra.registered, updatedBy: extra.updatedBy, updatedAt: daysFromToday(-(2 + index)), draft };
  });
}

let base: TestRecord[] | undefined;

function baseRecords(): TestRecord[] {
  base ??= [...plans.flatMap(recordsFromPlan), ...recordsFromExtras()];
  return base;
}

/** A scheduled test whose time has come is live, as the server's clock would say. */
function withTime(record: TestRecord): TestRecord {
  return record.status === 'scheduled' && record.draft.opensAt && Date.parse(record.draft.opensAt) <= Date.now() ? { ...record, status: 'live' } : record;
}

const reviewOf = (record: TestRecord): ReviewStatus => record.review ?? (record.status === 'draft' ? 'draft' : 'approved');

/** Every test, with this browser's changes applied. Tests made here come first. */
export function allTests(withDeleted = false): TestRecord[] {
  const { created, edited } = overlay().tests;
  const gone = withDeleted ? new Set<Id>() : deletedIds('tests');
  const goneSeries = withDeleted ? new Set<Id>() : deletedIds('series');
  return [...created, ...baseRecords()]
    .map((record) => withTime(edited[record.id] ?? record))
    .filter((record) => !gone.has(record.id) && !goneSeries.has(record.draft.seriesId));
}

export function findTest(id: Id): TestRecord | undefined {
  return allTests().find((record) => record.id === id);
}

// ------------------------------------------------------------------ Reading

function seriesNameOf(seriesId: Id): string {
  return findAdminSeries(seriesId)?.name ?? 'Series removed';
}

export function toRow(record: TestRecord): AdminTestRow {
  const { draft } = record;
  return {
    id: record.id,
    name: draft.name,
    seriesId: draft.seriesId,
    seriesName: seriesNameOf(draft.seriesId),
    exam: draft.exam,
    status: record.status,
    opensAt: draft.opensAt,
    durationMinutes: draft.durationMinutes,
    totalQuestions: draft.sections.reduce((sum, section) => sum + section.questionCount, 0),
    addedQuestions: draft.sections.reduce((sum, section) => sum + section.questionIds.length, 0),
    registered: record.registered,
    updatedBy: record.updatedBy,
    reviewStatus: reviewOf(record),
  };
}

const order: Record<TestStatus, number> = { live: 0, scheduled: 1, draft: 1, ended: 2 };

/** Live first, then what is coming up by date, then finished tests with the newest first. */
function byImportance(a: TestRecord, b: TestRecord): number {
  const group = order[a.status] - order[b.status];
  if (group !== 0) return group;
  const left = a.draft.opensAt ? new Date(a.draft.opensAt).getTime() : Number.MAX_SAFE_INTEGER;
  const right = b.draft.opensAt ? new Date(b.draft.opensAt).getTime() : Number.MAX_SAFE_INTEGER;
  return a.status === 'ended' ? right - left : left - right;
}

export function listTests(query: TestListQuery): Paged<AdminTestRow> {
  const needle = (query.search ?? '').trim().toLowerCase();
  const found = allTests()
    .filter((record) => {
      if (query.status === 'to-check') return record.status === 'draft' && reviewOf(record) === 'submitted';
      if (query.status === 'approved') return record.status === 'draft' && reviewOf(record) === 'approved';
      return query.status ? record.status === query.status : true;
    })
    .filter((record) => (query.seriesId ? record.draft.seriesId === query.seriesId : true))
    .filter((record) => (needle.length === 0 ? true : record.draft.name.toLowerCase().includes(needle) || record.id.toLowerCase().includes(needle)))
    .sort(byImportance);
  const pageSize = query.pageSize ?? 10;
  const page = Math.max(1, query.page ?? 1);
  return { items: found.slice((page - 1) * pageSize, page * pageSize).map(toRow), total: found.length, page, pageSize };
}

export function detailOf(record: TestRecord, me: User): TestDetail {
  const byId = new Map(allQuestions().map((question) => [question.id, question] as const));
  const questions: QuestionListItem[] = [];
  for (const section of record.draft.sections) {
    for (const id of section.questionIds) {
      const question = byId.get(id);
      if (question) questions.push(toListItem(question));
    }
  }
  const preset = getExamPreset(record.draft.exam);
  return {
    ...record.draft,
    id: record.id,
    status: record.status,
    registered: record.registered,
    totalMarks: marksForQuestions(record.draft.exam, neededQuestions(record.draft.sections)),
    questions,
    marking: preset.marking,
    ...(record.closesAt ? { closesAt: record.closesAt } : {}),
    reviewStatus: reviewOf(record),
    ...(record.reviewNote ? { reviewNote: record.reviewNote } : {}),
    reviewedBy: record.reviewedBy ?? '',
    submittedAt: record.submittedAt ?? null,
    canEdit: refusalFor(me, record.draft) === null,
  };
}

function recordOrThrow(id: Id): TestRecord {
  const record = findTest(id);
  if (!record) {
    throw new ApiError(404, { code: 'TEST_NOT_FOUND', message: 'We could not find this test. It may have been deleted.' });
  }
  return record;
}

export function getTest(id: Id, me: User): TestDetail {
  return detailOf(recordOrThrow(id), me);
}

// ------------------------------------------------------------------ A teacher's own subjects

export function mySubjects(me: User): MyTestSubjects {
  return isAdmin(me.role) ? { all: true, subjects: [] } : { all: false, subjects: teacherSubjects(me.id) };
}

/** The same rule as the server: every section of the test has to take one of the teacher's subjects. */
function refusalFor(me: User, draft: TestDraft): ApiError | null {
  const mine = mySubjects(me);
  if (mine.all) return null;
  if (mine.subjects.length === 0) {
    return new ApiError(403, { code: 'NO_SUBJECTS_YET', message: 'An admin has not chosen your subjects yet. Ask them to do it under Staff and roles.' });
  }
  const family = getExamPreset(draft.exam).family;
  const own = mine.subjects.filter((subject) => subject.exam === family);
  const fits = own.length > 0 && draft.sections.every((section) => own.some((subject) => sectionAccepts(section.subject, subject.name)));
  return fits ? null : new ApiError(403, { code: 'TEST_NOT_YOUR_SUBJECT', message: 'This test has questions or sections outside your subjects. Ask an admin if one of your subjects is missing.' });
}

function checkMine(me: User, draft: TestDraft): void {
  const refusal = refusalFor(me, draft);
  if (refusal) throw refusal;
}

// ------------------------------------------------------------------ Writing

function lockedError(): ApiError {
  return new ApiError(409, { code: 'TEST_LOCKED', message: 'This test is open or finished, so it can no longer be changed.' });
}

function nextId(): Id {
  const count = overlay().tests.created.length;
  return `t-${String(5001 + count)}`;
}

function checkName(draft: TestDraft): void {
  if (draft.name.trim().length < 3) {
    throw new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Some fields need your attention.', details: { name: ['Give the test a name of at least 3 characters.'] } });
  }
}

function writeRecord(id: Id | null, draft: TestDraft, status: TestStatus, author: string, changes: Partial<TestRecord> = {}): TestRecord {
  const state = overlay().tests;
  const existing = id ? findTest(id) : undefined;
  if (existing && existing.status === 'ended') throw lockedError();
  const record: TestRecord = {
    ...existing,
    ...changes,
    id: existing?.id ?? nextId(),
    status,
    registered: existing?.registered ?? 0,
    updatedBy: author,
    updatedAt: daysFromToday(0),
    draft: { ...draft, name: draft.name.trim() },
  };
  if (existing && !state.created.some((item) => item.id === existing.id)) state.edited[record.id] = record;
  else if (existing) state.created = state.created.map((item) => (item.id === record.id ? record : item));
  else state.created = [record, ...state.created];
  persist();
  return record;
}

/** An admin's change keeps a test where it was. A teacher's change to a test that was sent or approved starts the checking again. */
function reviewAfterChange(existing: TestRecord | undefined, me: User): ReviewStatus {
  if (!existing) return 'draft';
  const current = reviewOf(existing);
  return isAdmin(me.role) || current === 'changes-requested' ? current : 'draft';
}

/** Saves the builder's fields. A scheduled test stays scheduled while it is complete and still approved. */
export function saveTest(id: Id | null, draft: TestDraft, me: User): TestDetail {
  checkName(draft);
  checkMine(me, draft);
  const existing = id ? recordOrThrow(id) : undefined;
  if (existing) {
    checkMine(me, existing.draft);
    if (existing.status === 'live' || existing.status === 'ended') throw lockedError();
  }
  const review = reviewAfterChange(existing, me);
  const staysScheduled = existing?.status === 'scheduled' && review === 'approved' && testBlockers(draft).length === 0;
  return detailOf(writeRecord(id, draft, staysScheduled ? 'scheduled' : 'draft', me.name, { review }), me);
}

function blockerMessage(blocker: TestBlocker): string {
  switch (blocker.code) {
    case 'name':
      return 'Give the test a name.';
    case 'series':
      return 'Choose the test series this test belongs to.';
    case 'duration':
      return 'Enter a duration of at least 5 minutes.';
    case 'language':
      return 'Choose at least one language.';
    case 'no-sections':
      return 'Add a section with questions.';
    case 'section-time':
      return `Set a time limit for ${blocker.sectionName}.`;
    case 'questions': {
      const only = blocker.sections.length === 1 ? blocker.sections[0] : undefined;
      const where = only ? `${only.name} ` : '';
      return `Add ${blocker.missing} more ${where}${blocker.missing === 1 ? 'question' : 'questions'} to finish this test.`;
    }
  }
}

/** A test this person may take the next step with. Students cannot see it yet. */
function openForStep(id: Id, me: User): TestRecord {
  const record = recordOrThrow(id);
  checkMine(me, record.draft);
  if (record.status === 'live' || record.status === 'ended') throw lockedError();
  return record;
}

function checkComplete(record: TestRecord): void {
  const blockers = testBlockers(record.draft);
  if (blockers.length > 0) {
    throw new ApiError(422, { code: 'TEST_NOT_READY', message: 'This test is not ready yet.', details: { test: blockers.map(blockerMessage) } });
  }
}

const wrongState = (): ApiError => new ApiError(409, { code: 'TEST_REVIEW_STATE', message: 'This test has moved on since you opened it. Load the page again to see where it stands.' });

export function submitTest(id: Id, me: User): TestDetail {
  const record = openForStep(id, me);
  checkComplete(record);
  if (!['draft', 'changes-requested'].includes(reviewOf(record))) throw wrongState();
  return detailOf(writeRecord(id, record.draft, 'draft', me.name, { review: 'submitted', submittedAt: new Date().toISOString(), reviewNote: undefined, reviewedBy: undefined }), me);
}

export function approveTest(id: Id, submittedAt: string | null, me: User): TestDetail {
  const record = openForStep(id, me);
  if ((record.submittedAt ?? null) !== submittedAt) {
    throw new ApiError(409, { code: 'TEST_CHANGED', message: 'This test was changed after you opened it. Load the page again and check the new version.' });
  }
  checkComplete(record);
  if (reviewOf(record) !== 'submitted') throw wrongState();
  return detailOf(writeRecord(id, record.draft, 'draft', record.updatedBy, { review: 'approved', reviewNote: undefined, reviewedBy: me.name }), me);
}

export function requestChanges(id: Id, note: string, me: User): TestDetail {
  const record = openForStep(id, me);
  if (note.trim().length === 0) throw new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Some fields need your attention.', details: { note: ['Write what has to change.'] } });
  if (!['submitted', 'approved'].includes(reviewOf(record))) throw wrongState();
  return detailOf(writeRecord(id, record.draft, 'draft', record.updatedBy, { review: 'changes-requested', reviewNote: note.trim(), reviewedBy: me.name }), me);
}

export function publishTest(id: Id, request: PublishTestRequest, me: User): TestDetail {
  const record = openForStep(id, me);
  if (reviewOf(record) !== 'approved') throw new ApiError(409, { code: 'TEST_NOT_APPROVED', message: 'An admin has to approve this test before it can go live.' });
  checkComplete(record);
  const later = request.opensAt !== undefined && Date.parse(request.opensAt) > Date.now();
  const opensAt = later && request.opensAt ? request.opensAt : new Date().toISOString();
  if (request.closesAt && Date.parse(request.closesAt) < Date.parse(opensAt) + record.draft.durationMinutes * 60_000) {
    throw new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Some fields need your attention.', details: { closesAt: ['Leave enough time for one whole attempt before the test closes.'] } });
  }
  return detailOf(writeRecord(id, { ...record.draft, opensAt }, later ? 'scheduled' : 'live', me.name, { review: 'approved', closesAt: request.closesAt }), me);
}

export function closeTest(id: Id, me: User): TestDetail {
  const record = recordOrThrow(id);
  checkMine(me, record.draft);
  if (record.status !== 'live') throw new ApiError(409, { code: 'TEST_NOT_LIVE', message: 'Only a live test can be ended.' });
  return detailOf(writeRecord(id, record.draft, 'ended', me.name, { closesAt: new Date().toISOString() }), me);
}

/** Puts questions from the bank into the sections of a test that has not opened, one section at a time. */
export function addQuestionsToTest(testId: Id, questionIds: Id[], me: User): AddQuestionsToTestResult {
  const record = findTest(testId);
  if (!record) throw new ApiError(404, { code: 'TEST_NOT_FOUND', message: 'We could not find this test. It may have been deleted.' });
  checkMine(me, record.draft);
  if (record.status === 'live' || record.status === 'ended') throw lockedError();

  const family = getExamPreset(record.draft.exam).family;
  const sections = record.draft.sections.map((section) => ({ ...section, questionIds: [...section.questionIds] }));
  const inTest = new Set(sections.flatMap((section) => section.questionIds));
  const result: AddQuestionsToTestResult = { added: 0, alreadyInTest: 0, noMatchingSection: 0, sectionFull: 0, notPublished: 0 };
  const byId = new Map(allQuestions().map((question) => [question.id, question] as const));

  for (const id of questionIds) {
    const question = byId.get(id);
    if (!question) continue;
    if (inTest.has(id)) {
      result.alreadyInTest += 1;
    } else if (question.status !== 'published') {
      result.notPublished += 1;
    } else {
      const matching = sections.filter((section) => question.exam === family && sectionAccepts(section.subject, question.subject));
      const open = matching.find((section) => section.questionIds.length < section.questionCount);
      if (matching.length === 0) {
        result.noMatchingSection += 1;
      } else if (!open) {
        result.sectionFull += 1;
      } else {
        open.questionIds.push(id);
        inTest.add(id);
        result.added += 1;
      }
    }
  }

  if (result.added > 0) {
    const review = reviewAfterChange(record, me);
    const staysScheduled = record.status === 'scheduled' && review === 'approved' && testBlockers({ ...record.draft, sections }).length === 0;
    writeRecord(testId, { ...record.draft, sections }, staysScheduled ? 'scheduled' : 'draft', me.name, { review });
  }
  return result;
}

/** Ended tests, newest first. The analytics screen offers these. */
export function upcomingRows(limit: number): AdminTestRow[] {
  return allTests()
    .filter((record) => record.status === 'live' || record.status === 'scheduled')
    .sort(byImportance)
    .slice(0, limit)
    .map(toRow);
}

export function endedTests(): AdminTestRow[] {
  return allTests()
    .filter((record) => record.status === 'ended')
    .sort(byImportance)
    .map(toRow);
}

