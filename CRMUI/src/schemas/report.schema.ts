import { z } from 'zod';

export const reportCategories = ['wrong-key', 'wrong-solution', 'unclear', 'typo', 'other'] as const;

/** The "Report an issue" form on a reviewed question. The messages are translation keys, read by the form. */
export const reportIssueSchema = z.object({
  category: z.enum(reportCategories),
  note: z
    .string()
    .trim()
    .min(10, 'result.report.noteShort')
    .max(500, 'result.report.noteLong'),
});

export type ReportIssueForm = z.infer<typeof reportIssueSchema>;
