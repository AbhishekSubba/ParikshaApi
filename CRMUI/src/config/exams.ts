import type { ExamFamily, ExamId, ExamPreset } from '@/types';

/** The five exam groups shown as filters and on the landing page, in display order. */
export const examFamilies: readonly ExamFamily[] = ['jee', 'neet', 'upsc', 'ssc', 'banking'];

export function isExamFamily(value: string | null): value is ExamFamily {
  return value !== null && (examFamilies as readonly string[]).includes(value);
}

/**
 * Presets for the exams the institute teaches. The test builder starts from these values
 * and a teacher can change any of them for a single test.
 */
export const examPresets: ExamPreset[] = [
  {
    id: 'jee-main',
    family: 'jee',
    name: 'JEE Main',
    shortName: 'JEE Main',
    durationMinutes: 180,
    totalQuestions: 75,
    totalMarks: 300,
    timingMode: 'overall',
    sections: [
      { id: 'physics', name: 'Physics', questionCount: 25 },
      { id: 'chemistry', name: 'Chemistry', questionCount: 25 },
      { id: 'mathematics', name: 'Mathematics', questionCount: 25 },
    ],
    marking: { single: { correct: 4, wrong: -1 }, numerical: { correct: 4, wrong: 0 } },
    languages: ['en', 'hi'],
  },
  {
    id: 'jee-advanced',
    family: 'jee',
    name: 'JEE Advanced',
    shortName: 'JEE Advanced',
    durationMinutes: 180,
    totalQuestions: 54,
    totalMarks: 198,
    timingMode: 'overall',
    sections: [
      { id: 'physics', name: 'Physics', questionCount: 18 },
      { id: 'chemistry', name: 'Chemistry', questionCount: 18 },
      { id: 'mathematics', name: 'Mathematics', questionCount: 18 },
    ],
    marking: {
      single: { correct: 3, wrong: -1 },
      multiple: { correct: 4, wrong: -2 },
      numerical: { correct: 4, wrong: 0 },
    },
    languages: ['en', 'hi'],
  },
  {
    id: 'neet-ug',
    family: 'neet',
    name: 'NEET UG',
    shortName: 'NEET UG',
    durationMinutes: 180,
    totalQuestions: 180,
    totalMarks: 720,
    timingMode: 'overall',
    sections: [
      { id: 'physics', name: 'Physics', questionCount: 45 },
      { id: 'chemistry', name: 'Chemistry', questionCount: 45 },
      { id: 'botany', name: 'Botany', questionCount: 45 },
      { id: 'zoology', name: 'Zoology', questionCount: 45 },
    ],
    marking: { single: { correct: 4, wrong: -1 } },
    languages: ['en', 'hi'],
  },
  {
    id: 'upsc-prelims',
    family: 'upsc',
    name: 'UPSC Prelims, General Studies Paper 1',
    shortName: 'UPSC Prelims',
    durationMinutes: 120,
    totalQuestions: 100,
    totalMarks: 200,
    timingMode: 'overall',
    sections: [{ id: 'gs1', name: 'General Studies', questionCount: 100 }],
    marking: { single: { correct: 2, wrong: -0.67 } },
    languages: ['en', 'hi'],
  },
  {
    id: 'ssc-cgl',
    family: 'ssc',
    name: 'SSC CGL Tier 1',
    shortName: 'SSC CGL',
    durationMinutes: 60,
    totalQuestions: 100,
    totalMarks: 200,
    timingMode: 'overall',
    sections: [
      { id: 'reasoning', name: 'General Intelligence and Reasoning', questionCount: 25 },
      { id: 'awareness', name: 'General Awareness', questionCount: 25 },
      { id: 'quant', name: 'Quantitative Aptitude', questionCount: 25 },
      { id: 'english', name: 'English Comprehension', questionCount: 25 },
    ],
    marking: { single: { correct: 2, wrong: -0.5 } },
    languages: ['en', 'hi'],
  },
  {
    id: 'bank-po',
    family: 'banking',
    name: 'Bank PO Prelims',
    shortName: 'Bank PO',
    durationMinutes: 60,
    totalQuestions: 100,
    totalMarks: 100,
    timingMode: 'sectional',
    sections: [
      { id: 'english', name: 'English Language', questionCount: 30, durationMinutes: 20 },
      { id: 'quant', name: 'Quantitative Aptitude', questionCount: 35, durationMinutes: 20 },
      { id: 'reasoning', name: 'Reasoning Ability', questionCount: 35, durationMinutes: 20 },
    ],
    marking: { single: { correct: 1, wrong: -0.25 } },
    languages: ['en', 'hi'],
  },
];

export function getExamPreset(id: ExamId): ExamPreset {
  const preset = examPresets.find((p) => p.id === id);
  if (!preset) {
    throw new Error(`Unknown exam preset: ${id}`);
  }
  return preset;
}
