import type { Id, IsoDate, PageQuery, Paged } from './common';

export type InstalmentStatus = 'paid' | 'overdue' | 'due-soon' | 'upcoming';

export interface Instalment {
  no: number;
  amount: number;
  /** How much of this instalment has been paid. A part payment leaves the instalment open. */
  paidAmount: number;
  dueOn: IsoDate;
  /** The day the last part was paid. */
  paidOn?: IsoDate;
  receiptNos: string[];
  status: InstalmentStatus;
}

export type FeeStatus = 'paid-in-full' | 'on-track' | 'due-soon' | 'overdue';

export type PaymentMode = 'cash' | 'upi' | 'card' | 'bank-transfer' | 'cheque';

export interface FeePayment {
  receiptNo: string;
  amount: number;
  paidOn: IsoDate;
  mode: PaymentMode;
  /** UPI reference, cheque number or bank reference. */
  reference?: string;
  recordedBy: string;
}

export interface NextInstalment {
  no: number;
  /** What is still to pay on this instalment. */
  amount: number;
  dueOn: IsoDate;
}

/** One line of the students table. */
export interface FeeRow {
  studentId: Id;
  studentName: string;
  batchId: Id;
  batchName: string;
  totalFee: number;
  paid: number;
  balance: number;
  next: NextInstalment | null;
  status: FeeStatus;
  /** Whether the family agreed to receive WhatsApp messages. */
  whatsappOptIn: boolean;
}

export interface FeePlan extends FeeRow {
  instalments: Instalment[];
  payments: FeePayment[];
}

export interface FeeSummary {
  studentsOnPlans: number;
  collectedThisMonth: number;
  paymentsThisMonth: number;
  dueThisWeek: number;
  dueThisWeekStudents: number;
  overdue: number;
  overdueStudents: number;
  totalBalance: number;
}

export interface FeeQuery extends PageQuery {
  batchId?: Id;
  status?: FeeStatus;
}

export interface FeePage extends Paged<FeeRow> {
  summary: FeeSummary;
  batches: { id: Id; name: string }[];
}

export interface RecordPaymentRequest {
  amount: number;
  mode: PaymentMode;
  paidOn: IsoDate;
  reference: string;
}

export interface ReminderResult {
  studentName: string;
  /** What the message said, with the student's details filled in. */
  message: string;
}
