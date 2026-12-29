import { z } from 'zod';

export const recordPaymentSchema = z.object({
  studentId: z.string().min(1, 'Choose the student'),
  amount: z.number().positive('Enter an amount above zero'),
  method: z.enum(['upi', 'cash', 'card', 'bank-transfer', 'cheque']),
  paidOn: z.string().min(1, 'Choose the date'),
  reference: z.string().trim().max(60).optional(),
});

export type RecordPaymentForm = z.infer<typeof recordPaymentSchema>;
