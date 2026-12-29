import type { MarkingLine, Passage, Question, QuestionLanguage } from '@/types';

/** A paper: the questions of one test in the order the student sees them, grouped into sections. */
export interface Paper {
  testId: string;
  sections: { id: string; name: string; questionIds: string[] }[];
  questions: Question[];
  passages: Passage[];
  marking: MarkingLine[];
  languages: QuestionLanguage[];
}

export function paperQuestionCount(paper: Paper): number {
  return paper.questions.length;
}
