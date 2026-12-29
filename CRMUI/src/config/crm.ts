import type { CallOutcome, ExamFamily, ExamId, FeeStatus, FollowUpKind, LeadLevel, LeadSource, LeadStage, LostReason, PaymentMode, StaffRole } from '@/types';

/** The columns of the leads board, left to right. */
export const leadStages: readonly LeadStage[] = ['new', 'contacted', 'demo-booked', 'negotiation', 'admitted', 'lost'];

/** The stages where the family has not decided yet. */
export const openStages: readonly LeadStage[] = ['new', 'contacted', 'demo-booked', 'negotiation'];

/** The steps on the lead's page. A lost lead leaves the path, so "lost" is not one of them. */
export const pathStages: readonly LeadStage[] = ['new', 'contacted', 'demo-booked', 'negotiation', 'admitted'];

export function isOpenStage(stage: LeadStage): boolean {
  return openStages.includes(stage);
}

export const leadSources: readonly LeadSource[] = ['instagram', 'facebook', 'website', 'walk-in', 'referral', 'google'];

export const leadLevels: readonly LeadLevel[] = ['class-11', 'class-12', 'dropper', 'graduate'];

export const lostReasons: readonly LostReason[] = ['another-institute', 'fees-too-high', 'not-interested', 'unreachable', 'moved-city', 'other'];

export const callOutcomes: readonly CallOutcome[] = ['spoke', 'no-answer', 'busy', 'wrong-number'];

export const followUpKinds: readonly FollowUpKind[] = ['call', 'chat', 'visit', 'demo-class'];

export const paymentModes: readonly PaymentMode[] = ['upi', 'cash', 'card', 'bank-transfer', 'cheque'];

export const feeStatuses: readonly FeeStatus[] = ['overdue', 'due-soon', 'on-track', 'paid-in-full'];

/** The roles on the staff screen. Students are not staff. */
export const staffRoles: readonly StaffRole[] = ['admin', 'teacher', 'counsellor', 'accounts'];

export interface Program {
  id: ExamId;
  family: ExamFamily;
  /** Short name used on cards: "JEE 2028 · Class 11". */
  label: string;
  /** True when families ask about a year, such as JEE 2028. SSC CGL and Bank PO run every year. */
  yearly: boolean;
  /** The course fee the Add lead form starts with, in rupees. A counsellor can change it. */
  defaultFee: number;
}

/** What a lead can be interested in. */
export const programs: readonly Program[] = [
  { id: 'jee-main', family: 'jee', label: 'JEE', yearly: true, defaultFee: 120000 },
  { id: 'jee-advanced', family: 'jee', label: 'JEE Advanced', yearly: true, defaultFee: 135000 },
  { id: 'neet-ug', family: 'neet', label: 'NEET', yearly: true, defaultFee: 95000 },
  { id: 'upsc-prelims', family: 'upsc', label: 'UPSC', yearly: true, defaultFee: 72000 },
  { id: 'ssc-cgl', family: 'ssc', label: 'SSC CGL', yearly: false, defaultFee: 18000 },
  { id: 'bank-po', family: 'banking', label: 'Bank PO', yearly: false, defaultFee: 14500 },
];

export function getProgram(id: ExamId): Program {
  const found = programs.find((program) => program.id === id);
  if (!found) throw new Error(`Unknown program ${id}`);
  return found;
}

/** The year options on the Add lead form: next year and the two after it. */
export function targetYearsFrom(currentYear: number): number[] {
  return [currentYear + 1, currentYear + 2, currentYear + 3];
}

/** A fee quote can have at most this scholarship and this many parts. */
export const MAX_SCHOLARSHIP_PERCENT = 30;
export const MAX_QUOTE_INSTALMENTS = 6;

/** A family counts as "due soon" when the next instalment is due within this many days. */
export const DUE_SOON_DAYS = 7;

/** The approved WhatsApp template that carries a fee quote. "Send quote on WhatsApp" uses it. */
export const QUOTE_TEMPLATE_ID = 'tpl-fee-quote';
