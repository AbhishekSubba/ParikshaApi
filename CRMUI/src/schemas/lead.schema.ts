import { z } from 'zod';

/** Indian mobile number: ten digits starting with 6, 7, 8 or 9. */
const indianMobile = z
  .string()
  .trim()
  .regex(/^[6-9]\d{9}$/, 'Enter a 10-digit mobile number');

export const leadFormSchema = z.object({
  name: z.string().trim().min(2, 'Enter the name'),
  phone: indianMobile,
  email: z
    .string()
    .trim()
    .refine((value) => value === '' || z.email().safeParse(value).success, 'Enter a valid email')
    .optional(),
  interest: z.string().min(1, 'Choose the exam and class'),
  source: z.enum(['Instagram ad', 'Facebook ad', 'Website form', 'Walk-in', 'Referral', 'Google search']),
  feeQuote: z.number().min(0, 'Fee cannot be negative'),
  counsellorId: z.string().min(1, 'Assign a counsellor'),
  nextFollowUpAt: z.string().optional(),
});

export type LeadForm = z.infer<typeof leadFormSchema>;
