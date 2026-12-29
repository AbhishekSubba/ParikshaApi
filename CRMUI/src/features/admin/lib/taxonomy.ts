import type { ExamFamily, TaxonomyExam } from '@/types';

/** Subjects of one exam, or of every exam when none is chosen. Each name appears once. */
export function subjectsOf(taxonomy: TaxonomyExam[], exam: ExamFamily | ''): string[] {
  const names = new Set<string>();
  for (const entry of taxonomy) {
    if (exam && entry.exam !== exam) continue;
    for (const subject of entry.subjects) names.add(subject.name);
  }
  return [...names];
}

/** Topics of one subject, within one exam or across every exam. */
export function topicsOf(taxonomy: TaxonomyExam[], exam: ExamFamily | '', subject: string): string[] {
  if (!subject) return [];
  const topics = new Set<string>();
  for (const entry of taxonomy) {
    if (exam && entry.exam !== exam) continue;
    for (const item of entry.subjects) {
      if (item.name === subject) item.topics.forEach((topic) => topics.add(topic));
    }
  }
  return [...topics].sort((a, b) => a.localeCompare(b));
}
