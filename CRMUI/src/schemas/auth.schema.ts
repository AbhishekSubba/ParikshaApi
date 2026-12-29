import { z } from 'zod';

/** The "use another account" field in the demo account chooser. */
export const googleEmailSchema = z.object({
  email: z.string().trim().min(1, 'Enter an email address').email('Enter a valid email address'),
});

export type GoogleEmailForm = z.infer<typeof googleEmailSchema>;
