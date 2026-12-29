import type { AttemptSession, MarkingLine, QuestionType, TestBrief, TestBriefSection } from '@/types';

/** What the instructions text needs. The instructions screen gets it from the test brief, the exam screen from the running attempt. */
export interface InstructionsData {
  durationMinutes: number;
  totalQuestions: number;
  totalMarks: number;
  sections: TestBriefSection[];
  marking: MarkingLine[];
  warnOnTabSwitch: boolean;
  /** 0 means there is no limit. */
  tabSwitchLimit: number;
}

export function instructionsFromBrief(brief: TestBrief): InstructionsData {
  return {
    durationMinutes: brief.durationMinutes,
    totalQuestions: brief.totalQuestions,
    totalMarks: brief.totalMarks,
    sections: brief.sections,
    marking: brief.marking,
    warnOnTabSwitch: brief.warnOnTabSwitch,
    tabSwitchLimit: brief.tabSwitchLimit,
  };
}

const typeOrder: readonly QuestionType[] = ['single', 'multiple', 'numerical', 'passage'];

/** Builds the same summary from the paper that is open, so the student can read the rules again without leaving the test. */
export function instructionsFromSession(session: AttemptSession): InstructionsData {
  const byType = new Map<QuestionType, MarkingLine>();
  let totalMarks = 0;
  for (const question of session.questions) {
    totalMarks += question.marking.correct;
    if (byType.has(question.type)) continue;
    byType.set(question.type, {
      type: question.type,
      correct: question.marking.correct,
      wrong: question.marking.wrong,
      partialPerOption: question.marking.partialPerOption,
    });
  }

  return {
    durationMinutes: session.durationMinutes,
    totalQuestions: session.questions.length,
    totalMarks,
    sections: session.sections.map((section) => ({ id: section.id, name: section.name, questionCount: section.questionIds.length })),
    marking: typeOrder.flatMap((type) => {
      const line = byType.get(type);
      return line ? [line] : [];
    }),
    warnOnTabSwitch: session.warnOnTabSwitch,
    tabSwitchLimit: session.tabSwitchLimit,
  };
}
