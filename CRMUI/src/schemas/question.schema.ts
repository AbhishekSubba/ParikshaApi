import { z } from 'zod';

/**
 * The question editor. Rich text fields hold HTML. The messages are translation keys.
 * A draft only needs a place in the bank. Whether the question is complete enough to publish
 * is decided by checklistFor() in lib/questionRules.ts, which the server also uses.
 */
export const questionFormSchema = z
  .object({
    exam: z.enum(['jee', 'neet', 'upsc', 'ssc', 'banking']),
    subject: z.string().min(1, 'admin.validation.subject'),
    topic: z.string().min(1, 'admin.validation.topic'),
    type: z.enum(['single', 'multiple', 'numerical', 'passage']),
    difficulty: z.enum(['easy', 'medium', 'hard']),
    stem: z.string(),
    options: z.array(z.object({ key: z.string(), html: z.string() })),
    correctKeys: z.array(z.string()),
    numericValue: z.string(),
    numericTolerance: z.string(),
    solution: z.string(),
    marksCorrect: z.number({ error: 'admin.validation.marks' }).min(0.25, 'admin.validation.marks').max(20, 'admin.validation.marks'),
    /** How many marks are taken off for a wrong answer, written as a positive number. */
    marksLost: z.number({ error: 'admin.validation.marksLost' }).min(0, 'admin.validation.marksLost').max(20, 'admin.validation.marksLost'),
    passageTitle: z.string(),
    passageBody: z.string(),
    figureSrc: z.string(),
    figureAlt: z.string(),
    figureCaption: z.string(),
  })
  .superRefine((value, ctx) => {
    if (value.type === 'numerical') {
      const answer = value.numericValue.trim();
      if (answer.length > 0 && !Number.isFinite(Number(answer.replace('−', '-')))) {
        ctx.addIssue({ code: 'custom', path: ['numericValue'], message: 'admin.validation.numeric' });
      }
      const tolerance = value.numericTolerance.trim();
      if (tolerance.length > 0 && !(Number(tolerance) >= 0)) {
        ctx.addIssue({ code: 'custom', path: ['numericTolerance'], message: 'admin.validation.tolerance' });
      }
    }
    if (value.figureSrc.trim().length > 0 && value.figureAlt.trim().length === 0) {
      ctx.addIssue({ code: 'custom', path: ['figureAlt'], message: 'admin.validation.figureAlt' });
    }
  });

export type QuestionForm = z.infer<typeof questionFormSchema>;

/** "Change topic" on the selected questions in the bank. */
export const changeTopicSchema = z.object({
  subject: z.string().min(1, 'admin.validation.subject'),
  topic: z.string().min(1, 'admin.validation.topic'),
});

export type ChangeTopicForm = z.infer<typeof changeTopicSchema>;

/** "Add to test" on the selected questions in the bank. */
export const addToTestSchema = z.object({
  testId: z.string().min(1, 'admin.validation.chooseTest'),
});

export type AddToTestForm = z.infer<typeof addToTestSchema>;
