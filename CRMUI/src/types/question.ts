import type { Id, IsoDate, RichText } from './common';
import type { Difficulty, ExamFamily, MarkingScheme, QuestionType } from './exam';
import type { QuestionLanguage } from './student';

export type QuestionStatus = 'draft' | 'in-review' | 'published' | 'archived';

export interface QuestionOption {
  /** "A", "B", "C" or "D". */
  key: string;
  text: RichText;
}

export interface NumericAnswer {
  value: number;
  /** Absolute tolerance. 0 means an exact match. */
  tolerance: number;
}

/** The question written in another language. Missing options or text fall back to English. */
export interface QuestionTranslation {
  stem: RichText;
  options: QuestionOption[];
  solution: RichText;
}

/** A picture that goes with a question. Always has a text description for screen readers. */
export interface QuestionFigure {
  src: string;
  alt: string;
  caption?: string;
}

export interface Question {
  /** For example "Q-10482". */
  id: Id;
  exam: ExamFamily;
  subject: string;
  topic: string;
  type: QuestionType;
  difficulty: Difficulty;
  stem: RichText;
  /** Empty for numerical questions. */
  options: QuestionOption[];
  /** Keys of the correct options. One key for "single", one or more for "multiple". */
  correctKeys: string[];
  /** Only for numerical questions. */
  numericAnswer?: NumericAnswer;
  solution: RichText;
  marking: MarkingScheme;
  status: QuestionStatus;
  /** How many tests use this question. */
  usedInTests: number;
  updatedAt: IsoDate;
  createdBy: string;
  /** Passage questions share a passage. */
  passageId?: Id;
  figure?: QuestionFigure;
  /** English is the base text. Other languages are listed here when they exist. */
  translations?: Partial<Record<QuestionLanguage, QuestionTranslation>>;
}

export interface Passage {
  id: Id;
  title: string;
  body: RichText;
}
