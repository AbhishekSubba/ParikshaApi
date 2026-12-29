import { z } from 'zod';
import { isGmail } from '@/lib/gmail';

const phone = z
  .string()
  .trim()
  .refine((value) => value.length === 0 || /^[6-9]\d{9}$/.test(value), 'admin.validation.phone');

/** The Add student form. An empty batch means the student only takes tests online. */
export const studentSchema = z.object({
  name: z.string().trim().min(2, 'admin.validation.studentName'),
  email: z
    .string()
    .trim()
    .min(1, 'admin.validation.emailEmpty')
    .refine((value) => value.length === 0 || isGmail(value), 'admin.validation.gmail'),
  phone,
  city: z.string().trim().max(60, 'admin.validation.city'),
  batchId: z.string(),
  seriesIds: z.array(z.string()),
});

export type StudentForm = z.infer<typeof studentSchema>;

export const batchSchema = z.object({
  name: z.string().trim().min(5, 'admin.validation.batchName').max(60, 'admin.validation.batchName'),
  exam: z.enum(['jee', 'neet', 'upsc', 'ssc', 'banking']),
  schedule: z.string().trim().min(5, 'admin.validation.batchSchedule').max(80, 'admin.validation.batchSchedule'),
  startsOn: z.string().min(1, 'admin.validation.batchStart'),
  teacherName: z.string().trim().min(2, 'admin.validation.batchTeacher'),
  seats: z.number({ error: 'admin.validation.batchSeats' }).int('admin.validation.batchSeats').min(1, 'admin.validation.batchSeats').max(500, 'admin.validation.batchSeats'),
  feePerStudent: z.number({ error: 'admin.validation.batchFee' }).min(0, 'admin.validation.batchFee').max(1000000, 'admin.validation.batchFee'),
  seriesIds: z.array(z.string()),
});

export type BatchForm = z.infer<typeof batchSchema>;

/** One Gmail address on each line, or separated by commas. */
export function parseEmails(text: string): string[] {
  return [...new Set(text.split(/[\s,;]+/).map((item) => item.trim().toLowerCase()).filter((item) => item.length > 0))];
}

export const addToBatchSchema = z.object({
  emails: z
    .string()
    .trim()
    .min(1, 'admin.validation.emailsEmpty')
    .superRefine((value, ctx) => {
      const bad = parseEmails(value).find((email) => !isGmail(email));
      if (bad) ctx.addIssue({ code: 'custom', message: 'admin.validation.emailsBad' });
    }),
});

export type AddToBatchForm = z.infer<typeof addToBatchSchema>;
