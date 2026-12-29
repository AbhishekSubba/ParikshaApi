import { examFamilies } from '@/config/exams';
import type { ExamFamily, TaxonomyExam } from '@/types';
import { originalQuestions } from './bank';
import { subjectsByExam } from './content';

let cache: TaxonomyExam[] | undefined;

/** Topics are collected from the questions in the bank, so a filter never offers a topic with no questions. */
export function taxonomy(): TaxonomyExam[] {
  if (cache) return cache;
  cache = examFamilies.map((exam: ExamFamily) => ({
    exam,
    subjects: subjectsByExam[exam].map((subject) => {
      const topics = new Set<string>();
      for (const question of originalQuestions()) {
        if (question.exam === exam && question.subject === subject) topics.add(question.topic);
      }
      return { name: subject, topics: [...topics].sort((a, b) => a.localeCompare(b)) };
    }),
  }));
  return cache;
}

export function topicsFor(exam: ExamFamily, subject: string): string[] {
  return taxonomy().find((entry) => entry.exam === exam)?.subjects.find((entry) => entry.name === subject)?.topics ?? [];
}
