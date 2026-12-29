import type { Question, QuestionLanguage, QuestionOption, RichText } from '@/types';

export interface LocalizedText {
  stem: RichText;
  options: QuestionOption[];
  solution: RichText;
  /** The language the text is really in. English when the question has no translation. */
  language: QuestionLanguage;
}

/** The question in the language the student chose. Anything missing falls back to English. */
export function localize(question: Question, language: QuestionLanguage): LocalizedText {
  const translation = language === 'en' ? undefined : question.translations?.[language];
  return {
    stem: translation?.stem ?? question.stem,
    options: translation && translation.options.length > 0 ? translation.options : question.options,
    solution: translation?.solution ?? question.solution,
    language: translation ? language : 'en',
  };
}
