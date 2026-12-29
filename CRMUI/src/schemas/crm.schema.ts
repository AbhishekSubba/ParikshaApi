import { z } from 'zod';
import { MAX_QUOTE_INSTALMENTS, MAX_SCHOLARSHIP_PERCENT } from '@/config/crm';
import { isGmail } from '@/lib/gmail';
import { fromLocalInput } from '@/lib/ist';
import { payableFee } from '@/lib/quote';
import { unknownVariablesIn } from '@/lib/templates';

const sources = ['instagram', 'facebook', 'website', 'walk-in', 'referral', 'google'] as const;
const levels = ['class-11', 'class-12', 'dropper', 'graduate'] as const;
const programIds = ['jee-main', 'jee-advanced', 'neet-ug', 'upsc-prelims', 'ssc-cgl', 'bank-po'] as const;
const roles = ['admin', 'teacher', 'counsellor', 'accounts'] as const;

/** A "date and time" field that may be left empty. When it has a value, the value must be a real time. */
const optionalMoment = z.string().refine((value) => value === '' || fromLocalInput(value) !== null, 'crm.validation.moment');

const money = (message: string, min: number, max: number) =>
  z
    .number({ error: message })
    .int(message)
    .min(min, message)
    .max(max, message);

// ------------------------------------------------------------------ Leads

export const leadSchema = z.object({
  name: z.string().trim().min(2, 'crm.validation.leadName').max(80, 'crm.validation.leadName'),
  phone: z
    .string()
    .trim()
    .refine((value) => /^[6-9]\d{9}$/.test(value.replace(/\D/g, '').slice(-10)), 'crm.validation.phone'),
  email: z.string().trim().refine((value) => value === '' || /^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(value), 'crm.validation.email'),
  city: z.string().trim().max(60, 'crm.validation.city'),
  parentName: z.string().trim().max(80, 'crm.validation.parentName'),
  programId: z.enum(programIds),
  level: z.enum(levels),
  targetYear: z.number(),
  source: z.enum(sources),
  referredBy: z.string().trim().max(80, 'crm.validation.referredBy'),
  preferredBatch: z.string().trim().max(80, 'crm.validation.preferredBatch'),
  counsellorId: z.string().min(1, 'crm.validation.counsellor'),
  courseFee: money('crm.validation.courseFee', 1000, 500000),
  whatsappOptIn: z.boolean(),
  followUpAt: optionalMoment,
});

export type LeadForm = z.infer<typeof leadSchema>;

export const lostSchema = z
  .object({
    reason: z.enum(['another-institute', 'fees-too-high', 'not-interested', 'unreachable', 'moved-city', 'other']),
    note: z.string().trim().max(300, 'crm.validation.lostNote'),
  })
  .superRefine((value, ctx) => {
    if (value.reason === 'other' && value.note.length < 3) ctx.addIssue({ code: 'custom', path: ['note'], message: 'crm.validation.lostOther' });
  });

export type LostForm = z.infer<typeof lostSchema>;

export const quoteSchema = z
  .object({
    courseFee: money('crm.validation.courseFee', 1000, 500000),
    scholarshipPercent: z
      .number({ error: 'crm.validation.scholarship' })
      .int('crm.validation.scholarship')
      .min(0, 'crm.validation.scholarship')
      .max(MAX_SCHOLARSHIP_PERCENT, 'crm.validation.scholarship'),
    instalmentCount: z
      .number({ error: 'crm.validation.instalmentCount' })
      .int('crm.validation.instalmentCount')
      .min(1, 'crm.validation.instalmentCount')
      .max(MAX_QUOTE_INSTALMENTS, 'crm.validation.instalmentCount'),
    admissionPayment: z.number({ error: 'crm.validation.admissionPayment' }).int('crm.validation.admissionPayment').min(0, 'crm.validation.admissionPayment'),
  })
  .superRefine((value, ctx) => {
    if (value.instalmentCount <= 1) return;
    const payable = payableFee(value.courseFee, value.scholarshipPercent);
    if (value.admissionPayment < 1 || value.admissionPayment >= payable) {
      ctx.addIssue({ code: 'custom', path: ['admissionPayment'], message: 'crm.validation.admissionPayment' });
    }
  });

export type QuoteForm = z.infer<typeof quoteSchema>;

export const noteSchema = z.object({ text: z.string().trim().min(3, 'crm.validation.noteText').max(600, 'crm.validation.noteText') });
export type NoteForm = z.infer<typeof noteSchema>;

export const callSchema = z.object({
  outcome: z.enum(['spoke', 'no-answer', 'busy', 'wrong-number']),
  minutes: z.number({ error: 'crm.validation.minutes' }).int('crm.validation.minutes').min(0, 'crm.validation.minutes').max(180, 'crm.validation.minutes'),
  text: z.string().trim().min(3, 'crm.validation.noteText').max(600, 'crm.validation.noteText'),
});
export type CallForm = z.infer<typeof callSchema>;

export const followUpSchema = z.object({
  kind: z.enum(['call', 'chat', 'visit', 'demo-class']),
  dueAt: z.string().refine((value) => fromLocalInput(value) !== null, 'crm.validation.moment'),
  note: z.string().trim().max(300, 'crm.validation.followUpNote'),
});
export type FollowUpForm = z.infer<typeof followUpSchema>;

// ------------------------------------------------------------------ Fees

const paymentModes = ['upi', 'cash', 'card', 'bank-transfer', 'cheque'] as const;

/** The Record payment form. The most a family can pay is what they still owe. */
export function paymentSchema(balance: number, today: string) {
  return z
    .object({
      amount: z
        .number({ error: 'crm.validation.amount' })
        .int('crm.validation.amount')
        .min(1, 'crm.validation.amount')
        .max(balance, 'crm.validation.amountTooMuch'),
      mode: z.enum(paymentModes),
      paidOn: z
        .string()
        .min(1, 'crm.validation.paidOn')
        .refine((value) => value <= today, 'crm.validation.paidOnFuture'),
      reference: z.string().trim().max(60, 'crm.validation.reference'),
    })
    .superRefine((value, ctx) => {
      if ((value.mode === 'cheque' || value.mode === 'bank-transfer') && value.reference.length < 4) {
        ctx.addIssue({ code: 'custom', path: ['reference'], message: value.mode === 'cheque' ? 'crm.validation.chequeNo' : 'crm.validation.bankRef' });
      }
    });
}

export type PaymentForm = z.infer<ReturnType<typeof paymentSchema>>;

// ------------------------------------------------------------------ WhatsApp

export const templateSchema = z.object({
  name: z.string().trim().min(3, 'crm.validation.templateName').max(60, 'crm.validation.templateName'),
  body: z
    .string()
    .trim()
    .min(20, 'crm.validation.templateBody')
    .max(600, 'crm.validation.templateBodyLong')
    .refine((value) => unknownVariablesIn(value).length === 0, 'crm.validation.templateVariable'),
});
export type TemplateForm = z.infer<typeof templateSchema>;

export const campaignSchema = z
  .object({
    name: z.string().trim().min(3, 'crm.validation.campaignName').max(80, 'crm.validation.campaignName'),
    templateId: z.string().min(1, 'crm.validation.campaignTemplate'),
    audience: z.string().min(1, 'crm.validation.campaignAudience'),
    when: z.enum(['now', 'later', 'draft']),
    scheduledAt: z.string(),
  })
  .superRefine((value, ctx) => {
    if (value.when === 'later' && fromLocalInput(value.scheduledAt) === null) {
      ctx.addIssue({ code: 'custom', path: ['scheduledAt'], message: 'crm.validation.moment' });
    }
  });
export type CampaignForm = z.infer<typeof campaignSchema>;

// ------------------------------------------------------------------ Staff

export const inviteSchema = z.object({
  name: z.string().trim().min(2, 'crm.validation.staffName').max(80, 'crm.validation.staffName'),
  email: z
    .string()
    .trim()
    .min(1, 'crm.validation.emailEmpty')
    .refine((value) => value.length === 0 || isGmail(value), 'crm.validation.gmail'),
  role: z.enum(roles),
  area: z.string().trim().max(60, 'crm.validation.area'),
});
export type InviteForm = z.infer<typeof inviteSchema>;

export const staffEditSchema = z.object({
  role: z.enum(roles),
  area: z.string().trim().max(60, 'crm.validation.area'),
});
export type StaffEditForm = z.infer<typeof staffEditSchema>;
