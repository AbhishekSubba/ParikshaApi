import { getExamPreset } from '@/config/exams';
import type { BuilderSection, ExamId, MarkingScheme, QuestionType, TestDraft } from '@/types';

/**
 * Rules for building a test. The builder screen uses them to show what is missing,
 * and the mock API uses the same ones to refuse a test that is not ready, as the real API will.
 */

/** UPSC papers have one General Studies section. It takes questions from every UPSC subject. */
export const GENERAL_STUDIES = 'General Studies';

/** Exam pattern section names and the subject the question bank calls the same thing. */
const bankSubjectByName: Record<string, string> = {
  'General Intelligence and Reasoning': 'Reasoning',
  'Reasoning Ability': 'Reasoning',
  'General Awareness': 'General awareness',
  'Quantitative Aptitude': 'Quantitative aptitude',
  'English Comprehension': 'English',
  'English Language': 'English',
};

export function bankSubjectFor(sectionName: string): string {
  return bankSubjectByName[sectionName] ?? sectionName;
}

/** Whether a question with this subject can go into this section. */
export function sectionAccepts(sectionSubject: string, questionSubject: string): boolean {
  return sectionSubject === GENERAL_STUDIES || sectionSubject === questionSubject;
}

/** The empty sections of an exam pattern, ready to be filled. */
export function sectionsFromPreset(exam: ExamId, idPrefix: string): BuilderSection[] {
  const preset = getExamPreset(exam);
  return preset.sections.map((section) => ({
    id: `${idPrefix}-${section.id}`,
    name: section.name,
    subject: preset.family === 'upsc' ? GENERAL_STUDIES : bankSubjectFor(section.name),
    questionCount: section.questionCount,
    ...(section.durationMinutes !== undefined ? { durationMinutes: section.durationMinutes } : {}),
    questionIds: [],
  }));
}

/** Marks for some number of questions, following the exam's own ratio of marks to questions. */
export function marksForQuestions(exam: ExamId, questionCount: number): number {
  const preset = getExamPreset(exam);
  return Math.round(((preset.totalMarks * questionCount) / preset.totalQuestions) * 100) / 100;
}

export function neededQuestions(sections: BuilderSection[]): number {
  return sections.reduce((sum, section) => sum + section.questionCount, 0);
}

export function addedQuestions(sections: BuilderSection[]): number {
  return sections.reduce((sum, section) => sum + section.questionIds.length, 0);
}

export interface SectionShortfall {
  sectionId: string;
  name: string;
  missing: number;
}

/** Sections that have fewer questions than they need. */
export function shortfalls(sections: BuilderSection[]): SectionShortfall[] {
  return sections
    .filter((section) => section.questionIds.length < section.questionCount)
    .map((section) => ({ sectionId: section.id, name: section.name, missing: section.questionCount - section.questionIds.length }));
}

export function totalMissing(sections: BuilderSection[]): number {
  return shortfalls(sections).reduce((sum, item) => sum + item.missing, 0);
}

/** "+4 / −1" for one question type. A real minus sign, and no sign on zero. */
export function schemeText(scheme: MarkingScheme): string {
  const right = `+${formatMark(scheme.correct)}`;
  const wrong = scheme.wrong === 0 ? '0' : `−${formatMark(Math.abs(scheme.wrong))}`;
  return `${right} / ${wrong}`;
}

function formatMark(value: number): string {
  return String(Math.round(value * 100) / 100);
}

/** One line for the marking column, for example "+4 / −1, numerical +4 / 0". The first type is shown plainly. */
export function markingSummary(marking: Partial<Record<QuestionType, MarkingScheme>>, labels: Partial<Record<QuestionType, string>>): string {
  const entries = (Object.entries(marking) as [QuestionType, MarkingScheme][]).filter(([, scheme]) => scheme !== undefined);
  const [first, ...rest] = entries;
  if (!first) return '';
  const parts = [schemeText(first[1]), ...rest.map(([type, scheme]) => `${labels[type] ?? type} ${schemeText(scheme)}`)];
  return parts.join(', ');
}

export type ScheduleBlocker =
  | { code: 'name' }
  | { code: 'series' }
  | { code: 'opens' }
  | { code: 'opens-past' }
  | { code: 'duration' }
  | { code: 'language' }
  | { code: 'section-time'; sectionName: string }
  | { code: 'questions'; missing: number; sections: SectionShortfall[] };

/**
 * Everything that stops a test from being scheduled. An empty list means it is ready.
 * "now" is a parameter so a test can use a fixed time.
 */
export function scheduleBlockers(draft: TestDraft, now: Date): ScheduleBlocker[] {
  const blockers: ScheduleBlocker[] = [];
  if (draft.name.trim().length === 0) blockers.push({ code: 'name' });
  if (draft.seriesId.length === 0) blockers.push({ code: 'series' });
  if (!draft.opensAt) {
    blockers.push({ code: 'opens' });
  } else if (new Date(draft.opensAt).getTime() <= now.getTime()) {
    blockers.push({ code: 'opens-past' });
  }
  if (!Number.isFinite(draft.durationMinutes) || draft.durationMinutes < 5) blockers.push({ code: 'duration' });
  if (draft.languages.length === 0) blockers.push({ code: 'language' });
  if (draft.timingMode === 'sectional') {
    for (const section of draft.sections) {
      if (!section.durationMinutes || section.durationMinutes < 1) blockers.push({ code: 'section-time', sectionName: section.name });
    }
  }
  const missing = shortfalls(draft.sections);
  if (missing.length > 0) {
    blockers.push({ code: 'questions', missing: missing.reduce((sum, item) => sum + item.missing, 0), sections: missing });
  }
  return blockers;
}
