import { examPresets, getExamPreset } from '@/config/exams';
import { sectionAccepts } from '@/lib/testRules';
import type { BuilderSection, ExamId, MyTestSubjects } from '@/types';

/** Whether this person may put a section on this subject into a test. The server checks the same. */
export function mayUseSection(mine: MyTestSubjects, exam: ExamId, sectionSubject: string): boolean {
  if (mine.all) return true;
  const family = getExamPreset(exam).family;
  return mine.subjects.some((subject) => subject.exam === family && sectionAccepts(sectionSubject, subject.name));
}

export function ownSections(mine: MyTestSubjects, exam: ExamId, sections: BuilderSection[]): BuilderSection[] {
  return sections.filter((section) => mayUseSection(mine, exam, section.subject));
}

/** The exam patterns a person can make tests for. */
export function ownExams(mine: MyTestSubjects): ExamId[] {
  return examPresets.filter((preset) => mine.all || mine.subjects.some((subject) => subject.exam === preset.family)).map((preset) => preset.id);
}
