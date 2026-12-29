import { getExamPreset } from '@/config/exams';
import { scheduleBlockers, sectionsFromPreset } from '@/lib/testRules';
import { testDetailsSchema } from '@/schemas/test.schema';
import { toLocalInput } from './istInput';
import type { BuilderSection, ExamId, QuestionType, TestDetail, TestDraft, TestRules } from '@/types';

export const defaultTestRules: TestRules = {
  shuffleQuestions: true,
  shuffleOptions: true,
  warnOnTabSwitch: true,
  tabSwitchLimit: 3,
  showAnswersAfterTest: true,
  allowPause: false,
};

/** Everything an exam pattern decides: how long, how the clock works, which languages and which sections. */
export function patternFor(exam: ExamId): Pick<TestDraft, 'exam' | 'durationMinutes' | 'timingMode' | 'languages' | 'sections'> {
  const preset = getExamPreset(exam);
  return {
    exam,
    durationMinutes: preset.durationMinutes,
    timingMode: preset.timingMode,
    languages: [...preset.languages],
    sections: sectionsFromPreset(exam, 'new'),
  };
}

export function newDraft(exam: ExamId = 'jee-main'): TestDraft {
  return { name: '', seriesId: '', opensAt: null, rules: { ...defaultTestRules }, ...patternFor(exam) };
}

export function draftFromDetail(detail: TestDetail): TestDraft {
  return {
    name: detail.name,
    seriesId: detail.seriesId,
    exam: detail.exam,
    opensAt: detail.opensAt,
    durationMinutes: detail.durationMinutes,
    languages: [...detail.languages],
    timingMode: detail.timingMode,
    sections: detail.sections.map((section) => ({ ...section, questionIds: [...section.questionIds] })),
    rules: { ...detail.rules },
  };
}

export function hasQuestions(sections: BuilderSection[]): boolean {
  return sections.some((section) => section.questionIds.length > 0);
}

/** "3 hours", "90 minutes" or "2 hours 30 minutes", as numbers for the translation to put in words. */
export function durationParts(minutes: number): { hours: number; minutes: number } {
  const safe = Number.isFinite(minutes) ? Math.max(0, Math.round(minutes)) : 0;
  return { hours: Math.floor(safe / 60), minutes: safe % 60 };
}

/** How many questions of each type a section holds, from the questions the builder knows about. */
export function typeCounts(questionIds: string[], typeOf: (id: string) => QuestionType | undefined): Partial<Record<QuestionType, number>> {
  const counts: Partial<Record<QuestionType, number>> = {};
  for (const id of questionIds) {
    const type = typeOf(id);
    if (type) counts[type] = (counts[type] ?? 0) + 1;
  }
  return counts;
}

export type FieldKey = 'name' | 'series' | 'opens' | 'duration' | 'language';

/**
 * What is wrong with the top fields of a test, as translation keys. The name and the duration are checked by the form schema,
 * and the rest by the same rules the server uses to refuse scheduling, so the screen and the server never disagree.
 */
export function fieldErrors(draft: TestDraft, now: Date): Partial<Record<FieldKey, string>> {
  const errors: Partial<Record<FieldKey, string>> = {};
  const parsed = testDetailsSchema.safeParse({
    name: draft.name,
    seriesId: draft.seriesId,
    exam: draft.exam,
    opensAt: toLocalInput(draft.opensAt),
    durationMinutes: draft.durationMinutes,
  });
  if (!parsed.success) {
    for (const issue of parsed.error.issues) {
      if (issue.path[0] === 'name') errors.name = issue.message;
      if (issue.path[0] === 'durationMinutes') errors.duration = issue.message;
    }
  }
  for (const blocker of scheduleBlockers(draft, now)) {
    if (blocker.code === 'series') errors.series = 'admin.tests.blocker.series';
    if (blocker.code === 'opens') errors.opens = 'admin.tests.blocker.opens';
    if (blocker.code === 'opens-past') errors.opens = 'admin.tests.blocker.opensPast';
    if (blocker.code === 'language') errors.language = 'admin.tests.blocker.language';
  }
  return errors;
}
