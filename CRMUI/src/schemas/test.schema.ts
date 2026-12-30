import { z } from 'zod';

/**
 * The fields at the top of the test builder. Sections, rules and languages are edited on the screen itself,
 * and "what is missing" is worked out by testBlockers() in lib/testRules.ts, which the server also uses.
 * The messages are translation keys.
 */
export const testDetailsSchema = z.object({
  name: z.string().trim().min(3, 'admin.validation.testName').max(100, 'admin.validation.testName'),
  seriesId: z.string(),
  exam: z.enum(['jee-main', 'jee-advanced', 'neet-ug', 'upsc-prelims', 'ssc-cgl', 'bank-po']),
  durationMinutes: z
    .number({ error: 'admin.validation.duration' })
    .int('admin.validation.duration')
    .min(5, 'admin.validation.duration')
    .max(360, 'admin.validation.duration'),
});

export type TestDetailsForm = z.infer<typeof testDetailsSchema>;
