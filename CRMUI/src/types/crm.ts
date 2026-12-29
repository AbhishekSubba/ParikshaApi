import type { ExamFamily, ExamId } from './exam';
import type { Id, IsoDate, IsoDateTime } from './common';

// ------------------------------------------------------------------ Leads

export type LeadStage = 'new' | 'contacted' | 'demo-booked' | 'negotiation' | 'admitted' | 'lost';

export type LeadSource = 'instagram' | 'facebook' | 'website' | 'walk-in' | 'referral' | 'google';

export type LeadLevel = 'class-11' | 'class-12' | 'dropper' | 'graduate';

export type LostReason = 'another-institute' | 'fees-too-high' | 'not-interested' | 'unreachable' | 'moved-city' | 'other';

/** What the student is preparing for. The screens write it out in the reader's language, for example "JEE 2028 · Class 11". */
export interface LeadInterest {
  programId: ExamId;
  /** Null for exams that run every year, such as SSC CGL and Bank PO. */
  targetYear: number | null;
  level: LeadLevel;
}

/** One payment on a fee quote. The first is paid at admission and has no date. */
export interface QuoteInstalment {
  no: number;
  amount: number;
  /** Null for the payment at admission. */
  dueOn: IsoDate | null;
}

export interface FeeQuote {
  courseFee: number;
  /** Zero to thirty. */
  scholarshipPercent: number;
  /** The course fee after the scholarship. */
  payable: number;
  /** Paid on the day of admission. */
  admissionPayment: number;
  instalmentCount: number;
  schedule: QuoteInstalment[];
}

/** What the board card and the table row need. The phone number is always hidden here. */
export interface LeadSummary {
  id: Id;
  name: string;
  /** For example "98•••• 3210". The full number comes from the reveal call. */
  phoneMasked: string;
  interest: LeadInterest;
  exam: ExamFamily;
  source: LeadSource;
  stage: LeadStage;
  /** Fee after the scholarship, in rupees. */
  payable: number;
  counsellorId: Id;
  counsellorName: string;
  nextFollowUpAt: IsoDateTime | null;
  createdAt: IsoDateTime;
  /** Set when the lead is lost. */
  lostReason?: LostReason;
  lostNote?: string;
}

export interface LeadCounts {
  byStage: Record<LeadStage, number>;
  /** New, contacted, demo booked and negotiation. */
  open: number;
  /** What the open leads would pay if they all joined. */
  potentialFees: number;
  /** Leads whose next follow-up is due today or already late. */
  followUpDue: number;
}

export interface LeadList {
  items: LeadSummary[];
  counts: LeadCounts;
}

export interface LeadQuery {
  search?: string;
  counsellorId?: Id;
  exam?: ExamFamily;
  source?: LeadSource;
  /** Only leads with a follow-up due today or earlier. */
  followUpDue?: boolean;
}

export interface LeadDetail extends LeadSummary {
  email?: string;
  city: string;
  parentName?: string;
  /** For example "Morning, Mon–Sat". */
  preferredBatch?: string;
  /** Who referred the lead, when the source is Referral. */
  referredBy?: string;
  /** Whether the family agreed to receive WhatsApp messages. */
  whatsappOptIn: boolean;
  quote: FeeQuote;
  /** The nearest follow-up that is still open. */
  nextFollowUp: FollowUp | null;
}

export interface CreateLeadRequest {
  name: string;
  phone: string;
  email: string;
  city: string;
  parentName: string;
  programId: ExamId;
  level: LeadLevel;
  targetYear: number;
  source: LeadSource;
  referredBy: string;
  preferredBatch: string;
  counsellorId: Id;
  courseFee: number;
  whatsappOptIn: boolean;
  /** "2026-12-05T16:00" in Indian time, or empty for no follow-up yet. */
  followUpAt: string;
}

export interface MoveLeadRequest {
  stage: LeadStage;
  /** Required when the stage is "lost". */
  lostReason?: LostReason;
  lostNote?: string;
}

export interface UpdateQuoteRequest {
  courseFee: number;
  scholarshipPercent: number;
  admissionPayment: number;
  instalmentCount: number;
}

// ------------------------------------------------------------------ Timeline

/**
 * What happened. The title is not stored: the screen writes it from the code and the details, in the reader's language.
 * `stage-changed` carries `from` and `to`, `call` carries `outcome` and `minutes`, `whatsapp-sent` carries `template`,
 * `quote-updated` carries `payable`, `follow-up-scheduled` and `follow-up-done` carry `kind`, `created` carries `source`.
 */
export type LeadEventCode = 'created' | 'stage-changed' | 'note' | 'call' | 'whatsapp-sent' | 'quote-updated' | 'follow-up-scheduled' | 'follow-up-done';

export interface LeadEvent {
  id: Id;
  leadId: Id;
  code: LeadEventCode;
  params: Record<string, string | number>;
  /** What the staff member wrote, for a note or a call. */
  text?: string;
  at: IsoDateTime;
  byName: string;
}

export type CallOutcome = 'spoke' | 'no-answer' | 'busy' | 'wrong-number';

export type AddLeadEventRequest =
  | { kind: 'note'; text: string }
  | { kind: 'call'; outcome: CallOutcome; minutes: number; text: string };

export interface SendLeadWhatsAppRequest {
  templateId: Id;
}

// ------------------------------------------------------------------ Follow-ups

export type FollowUpKind = 'call' | 'chat' | 'visit' | 'demo-class';

export interface FollowUp {
  id: Id;
  leadId: Id;
  leadName: string;
  interest: LeadInterest;
  kind: FollowUpKind;
  dueAt: IsoDateTime;
  note: string;
  done: boolean;
  doneAt?: IsoDateTime;
  counsellorId: Id;
  counsellorName: string;
}

export interface FollowUpQuery {
  /** Monday of the week to show, "2026-11-30". The current week when left out. */
  weekStart?: IsoDate;
  /** Leave out for every counsellor. */
  counsellorId?: Id;
}

export interface FollowUpBoard {
  weekStart: IsoDate;
  weekEnd: IsoDate;
  /** Every follow-up in the week, done or not, oldest first. */
  week: FollowUp[];
  /** Open follow-ups that are late or due today, whatever week they fall in. Late ones come first. */
  attention: FollowUp[];
  counts: { overdue: number; dueToday: number; thisWeek: number };
}

export interface ScheduleFollowUpRequest {
  kind: FollowUpKind;
  dueAt: IsoDateTime;
  note: string;
}
