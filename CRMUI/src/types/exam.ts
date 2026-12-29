export type ExamFamily = 'jee' | 'neet' | 'upsc' | 'ssc' | 'banking';

export type ExamId = 'jee-main' | 'jee-advanced' | 'neet-ug' | 'upsc-prelims' | 'ssc-cgl' | 'bank-po';

export type QuestionType = 'single' | 'multiple' | 'numerical' | 'passage';

export type Difficulty = 'easy' | 'medium' | 'hard';

/** Marks for a right answer, a wrong answer and a skipped question. */
export interface MarkingScheme {
  correct: number;
  wrong: number;
}

/**
 * How the clock works for a test.
 * overall: one timer, students move freely between sections.
 * sectional: each section has its own timer and locks when it ends.
 */
export type TimingMode = 'overall' | 'sectional';

export interface ExamSectionPreset {
  id: string;
  name: string;
  questionCount: number;
  /** Only used when the timing mode is "sectional". */
  durationMinutes?: number;
}

/** Defaults the test builder starts from. Teachers can change every value. */
export interface ExamPreset {
  id: ExamId;
  family: ExamFamily;
  name: string;
  shortName: string;
  durationMinutes: number;
  totalQuestions: number;
  totalMarks: number;
  sections: ExamSectionPreset[];
  timingMode: TimingMode;
  /** Marking for each question type used by this exam. */
  marking: Partial<Record<QuestionType, MarkingScheme>>;
  languages: ('en' | 'hi')[];
}
