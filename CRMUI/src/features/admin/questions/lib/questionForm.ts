import { examPresets } from '@/config/exams';
import type { Difficulty, ExamFamily, MarkingScheme, QuestionDetail, QuestionInput, QuestionType } from '@/types';
import type { QuestionForm } from '@/schemas/question.schema';

const OPTION_KEYS = ['A', 'B', 'C', 'D'] as const;

/** The marks the exam pattern gives a question of this type. A passage question is marked like a single-answer one. */
export function defaultMarking(exam: ExamFamily, type: QuestionType): MarkingScheme {
  const wanted: QuestionType = type === 'passage' ? 'single' : type;
  const presets = examPresets.filter((preset) => preset.family === exam);
  for (const preset of presets) {
    const found = preset.marking[wanted];
    if (found) return found;
  }
  for (const preset of presets) {
    if (preset.marking.single) return preset.marking.single;
  }
  return { correct: 1, wrong: -0.25 };
}

/** Marks as the two form fields hold them: the penalty is written as a positive number. */
export function defaultMarks(exam: ExamFamily, type: QuestionType): { marksCorrect: number; marksLost: number } {
  const marking = defaultMarking(exam, type);
  return { marksCorrect: marking.correct, marksLost: Math.abs(marking.wrong) };
}

export function emptyForm(exam: ExamFamily = 'jee', difficulty: Difficulty = 'medium'): QuestionForm {
  return {
    exam,
    subject: '',
    topic: '',
    type: 'single',
    difficulty,
    stem: '',
    options: OPTION_KEYS.map((key) => ({ key, html: '' })),
    correctKeys: [],
    numericValue: '',
    numericTolerance: '0',
    solution: '',
    ...defaultMarks(exam, 'single'),
    passageTitle: '',
    passageBody: '',
    figureSrc: '',
    figureAlt: '',
    figureCaption: '',
  };
}

export function formFromDetail(question: QuestionDetail): QuestionForm {
  const options = OPTION_KEYS.map((key) => ({ key, html: question.options.find((option) => option.key === key)?.text.html ?? '' }));
  return {
    exam: question.exam,
    subject: question.subject,
    topic: question.topic,
    type: question.type,
    difficulty: question.difficulty,
    stem: question.stem.html,
    options,
    correctKeys: question.correctKeys,
    numericValue: question.numericAnswer ? String(question.numericAnswer.value) : '',
    numericTolerance: question.numericAnswer ? String(question.numericAnswer.tolerance) : '0',
    solution: question.solution.html,
    marksCorrect: question.marking.correct,
    marksLost: Math.abs(question.marking.wrong),
    passageTitle: question.passage?.title ?? '',
    passageBody: question.passage?.body.html ?? '',
    figureSrc: question.figure?.src ?? '',
    figureAlt: question.figure?.alt ?? '',
    figureCaption: question.figure?.caption ?? '',
  };
}

function parseNumber(text: string): number {
  return Number(text.trim().replace('−', '-'));
}

/** The question as the server takes it. Fields that do not belong to the chosen type are left out. */
export function inputFromForm(form: QuestionForm): QuestionInput {
  const isNumerical = form.type === 'numerical';
  const options = isNumerical ? [] : form.options.map((option) => ({ key: option.key, text: { html: option.html } }));
  const keys = isNumerical ? [] : form.correctKeys.filter((key) => options.some((option) => option.key === key));
  const hasNumber = isNumerical && form.numericValue.trim().length > 0 && Number.isFinite(parseNumber(form.numericValue));
  const tolerance = parseNumber(form.numericTolerance === '' ? '0' : form.numericTolerance);
  const figureSrc = form.figureSrc.trim();
  const caption = form.figureCaption.trim();

  return {
    exam: form.exam,
    subject: form.subject,
    topic: form.topic,
    type: form.type,
    difficulty: form.difficulty,
    stem: { html: form.stem },
    options,
    correctKeys: keys,
    ...(hasNumber ? { numericAnswer: { value: parseNumber(form.numericValue), tolerance: Number.isFinite(tolerance) && tolerance >= 0 ? tolerance : 0 } } : {}),
    solution: { html: form.solution },
    marking: { correct: form.marksCorrect, wrong: form.marksLost === 0 ? 0 : -form.marksLost },
    ...(figureSrc ? { figure: { src: figureSrc, alt: form.figureAlt.trim(), ...(caption ? { caption } : {}) } } : {}),
    ...(form.type === 'passage' ? { passage: { title: form.passageTitle.trim(), body: { html: form.passageBody } } } : {}),
  };
}
