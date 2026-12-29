import { ApiError } from '@/api/errors';
import { DUE_SOON_DAYS, paymentModes } from '@/config/crm';
import { toCsv } from '@/lib/csv';
import { addDays, isRealDate } from '@/lib/ist';
import type {
  FeePage,
  FeePayment,
  FeePlan,
  FeeQuery,
  FeeRow,
  FeeStatus,
  FeeSummary,
  Id,
  Instalment,
  InstalmentStatus,
  PaymentMode,
  RecordPaymentRequest,
  User,
} from '@/types';
import { allStudents, listBatches } from '../admin/people';
import { todayIst } from '../admin/dates';
import { mix, pick } from '../papers/helpers';
import { crm, persistCrm } from './store';

/** Days between two instalments: one every three months. */
const SPACING = 91;

/** Students whose number is above this were added in this browser, so they have paid nothing yet. */
const LAST_SEEDED_STUDENT = 8420;

interface BaseInstalment {
  no: number;
  amount: number;
  dueOn: string;
  paid: boolean;
  paidOn?: string;
  receiptNo?: string;
  mode?: PaymentMode;
}

interface BasePlan {
  studentId: Id;
  studentName: string;
  batchId: Id;
  batchName: string;
  totalFee: number;
  whatsappOptIn: boolean;
  instalments: BaseInstalment[];
}

const seedOf = (id: string): number => [...id].reduce((hash, char) => (hash * 31 + char.charCodeAt(0)) % 1_000_003, 7);

const modes: PaymentMode[] = ['upi', 'upi', 'cash', 'bank-transfer', 'card', 'upi'];

/** Whether the family agreed to WhatsApp messages. About nine in ten did. */
export function studentOptedIn(studentId: Id): boolean {
  return mix(seedOf(studentId), 83) % 10 !== 0;
}

function planFor(studentId: Id, studentName: string, batchId: Id, batchName: string, fee: number, today: string): BasePlan {
  const seed = seedOf(studentId);
  const count = fee < 50000 ? 2 : 3 + (mix(seed, 61) % 2);
  const each = Math.round(fee / count / 500) * 500;
  const amounts = Array.from({ length: count }, (_, index) => (index === count - 1 ? fee - each * (count - 1) : each));
  const number = Number(studentId.replace(/\D/g, ''));
  const joinedHere = number > LAST_SEEDED_STUDENT;

  // Where the family is in the plan: how many instalments are paid, and when the last paid one fell due.
  const share = (mix(seed, 71) % 1000) / 10;
  let paidCount: number;
  let nextDueInDays: number;
  if (joinedHere) {
    paidCount = 0;
    nextDueInDays = 3;
  } else if (share >= 82) {
    paidCount = count;
    nextDueInDays = -(1 + (mix(seed, 73) % 120));
  } else {
    paidCount = 1 + (mix(seed, 75) % (count - 1));
    const ago = share < 3.4 ? 92 + (mix(seed, 77) % 9) : share < 13.5 ? 85 + (mix(seed, 77) % 7) : 1 + (mix(seed, 77) % 83);
    nextDueInDays = SPACING - ago;
  }

  const instalments: BaseInstalment[] = amounts.map((amount, index) => {
    const no = index + 1;
    // Paid-in-full families: `nextDueInDays` is when the last one fell due. Everyone else: when the next unpaid one falls due.
    const dueOn = share >= 82 && !joinedHere
      ? addDays(today, nextDueInDays - (count - 1 - index) * SPACING)
      : addDays(today, nextDueInDays + (index - paidCount) * SPACING);
    const instalment: BaseInstalment = { no, amount, dueOn, paid: index < paidCount };
    if (instalment.paid) {
      instalment.paidOn = addDays(dueOn, -(mix(seed, 79, no) % 3));
      instalment.mode = pick(modes, mix(seed, 81, no));
    }
    return instalment;
  });

  return { studentId, studentName, batchId, batchName, totalFee: fee, whatsappOptIn: studentOptedIn(studentId), instalments };
}

interface Roster {
  today: string;
  plans: BasePlan[];
  /** How many receipts each year already has, so new ones carry on from there. */
  receiptsByYear: Map<string, number>;
}

let rosterCache: { key: string; roster: Roster } | undefined;

function roster(): Roster {
  const today = todayIst();
  const batches = new Map(listBatches().items.map((batch) => [batch.id, batch]));
  const students = allStudents().filter((student) => student.batchId && batches.has(student.batchId));
  const key = `${today}:${seedOf(students.map((student) => `${student.id}${student.batchId ?? ''}`).join('|'))}`;
  if (rosterCache?.key === key) return rosterCache.roster;

  const plans: BasePlan[] = [];
  for (const student of students) {
    const batch = batches.get(student.batchId ?? '');
    if (!batch) continue;
    plans.push(planFor(student.id, student.name, batch.id, batch.name, batch.feePerStudent, today));
  }
  // Receipt numbers run in the order the money came in.
  const paid: { plan: BasePlan; instalment: BaseInstalment }[] = [];
  for (const plan of plans) for (const instalment of plan.instalments) if (instalment.paid) paid.push({ plan, instalment });
  paid.sort((a, b) => (a.instalment.paidOn ?? '').localeCompare(b.instalment.paidOn ?? '') || a.plan.studentId.localeCompare(b.plan.studentId));
  const receiptsByYear = new Map<string, number>();
  for (const { instalment } of paid) {
    const year = (instalment.paidOn ?? today).slice(0, 4);
    const next = (receiptsByYear.get(year) ?? 0) + 1;
    receiptsByYear.set(year, next);
    instalment.receiptNo = `R-${year}-${String(next).padStart(4, '0')}`;
  }
  const built: Roster = { today, plans, receiptsByYear };
  rosterCache = { key, roster: built };
  return built;
}

// ------------------------------------------------------------------ Plans with this browser's payments on top

function statusOf(instalment: { amount: number; paidAmount: number; dueOn: string }, today: string): InstalmentStatus {
  if (instalment.paidAmount >= instalment.amount) return 'paid';
  if (instalment.dueOn < today) return 'overdue';
  if (instalment.dueOn <= addDays(today, DUE_SOON_DAYS)) return 'due-soon';
  return 'upcoming';
}

function build(base: BasePlan, today: string): FeePlan {
  const instalments: Instalment[] = base.instalments.map((item) => {
    const instalment: Instalment = {
      no: item.no,
      amount: item.amount,
      paidAmount: item.paid ? item.amount : 0,
      dueOn: item.dueOn,
      receiptNos: item.receiptNo ? [item.receiptNo] : [],
      status: 'upcoming',
    };
    if (item.paidOn) instalment.paidOn = item.paidOn;
    return instalment;
  });
  const payments: FeePayment[] = base.instalments
    .filter((item): item is BaseInstalment & { receiptNo: string; paidOn: string } => item.paid && item.receiptNo !== undefined && item.paidOn !== undefined)
    .map((item) => ({ receiptNo: item.receiptNo, amount: item.amount, paidOn: item.paidOn, mode: item.mode ?? 'upi', recordedBy: 'Sunil Rane' }));

  // Money recorded in this browser goes to the oldest unpaid instalment first.
  for (const payment of crm().fees.payments[base.studentId] ?? []) {
    let left = payment.amount;
    for (const instalment of instalments) {
      if (left <= 0) break;
      const room = instalment.amount - instalment.paidAmount;
      if (room <= 0) continue;
      const used = Math.min(room, left);
      instalment.paidAmount += used;
      instalment.paidOn = payment.paidOn;
      instalment.receiptNos = [...instalment.receiptNos, payment.receiptNo];
      left -= used;
    }
    payments.push(payment);
  }
  for (const instalment of instalments) instalment.status = statusOf(instalment, today);

  const paid = instalments.reduce((sum, item) => sum + item.paidAmount, 0);
  const open = instalments.find((item) => item.status !== 'paid');
  const status: FeeStatus = !open
    ? 'paid-in-full'
    : instalments.some((item) => item.status === 'overdue')
      ? 'overdue'
      : open.status === 'due-soon'
        ? 'due-soon'
        : 'on-track';

  return {
    studentId: base.studentId,
    studentName: base.studentName,
    batchId: base.batchId,
    batchName: base.batchName,
    totalFee: base.totalFee,
    paid,
    balance: base.totalFee - paid,
    next: open ? { no: open.no, amount: open.amount - open.paidAmount, dueOn: open.dueOn } : null,
    status,
    whatsappOptIn: base.whatsappOptIn,
    instalments,
    payments: payments.sort((a, b) => a.paidOn.localeCompare(b.paidOn) || a.receiptNo.localeCompare(b.receiptNo)),
  };
}

function plans(): FeePlan[] {
  const { plans: base, today } = roster();
  return base.map((plan) => build(plan, today));
}

function toRow(plan: FeePlan): FeeRow {
  const { instalments: _instalments, payments: _payments, ...row } = plan;
  return row;
}

const statusRank: Record<FeeStatus, number> = { overdue: 0, 'due-soon': 1, 'on-track': 2, 'paid-in-full': 3 };

function filtered(query: FeeQuery): FeePlan[] {
  const needle = (query.search ?? '').trim().toLowerCase();
  return plans()
    .filter((plan) => {
      if (query.batchId && plan.batchId !== query.batchId) return false;
      if (query.status && plan.status !== query.status) return false;
      if (!needle) return true;
      return plan.studentName.toLowerCase().includes(needle) || plan.payments.some((payment) => payment.receiptNo.toLowerCase().includes(needle));
    })
    .sort(
      (a, b) =>
        statusRank[a.status] - statusRank[b.status] ||
        (a.next?.dueOn ?? '9999').localeCompare(b.next?.dueOn ?? '9999') ||
        a.studentName.localeCompare(b.studentName),
    );
}

function summary(all: FeePlan[], today: string): FeeSummary {
  const month = today.slice(0, 7);
  let collectedThisMonth = 0;
  let paymentsThisMonth = 0;
  let dueThisWeek = 0;
  let dueThisWeekStudents = 0;
  let overdue = 0;
  let overdueStudents = 0;
  let totalBalance = 0;
  for (const plan of all) {
    totalBalance += plan.balance;
    for (const payment of plan.payments) {
      if (payment.paidOn.slice(0, 7) === month) {
        collectedThisMonth += payment.amount;
        paymentsThisMonth += 1;
      }
    }
    if (plan.status === 'due-soon' && plan.next) {
      dueThisWeek += plan.next.amount;
      dueThisWeekStudents += 1;
    }
    const late = plan.instalments.filter((item) => item.status === 'overdue');
    if (late.length > 0) {
      overdueStudents += 1;
      overdue += late.reduce((sum, item) => sum + (item.amount - item.paidAmount), 0);
    }
  }
  return { studentsOnPlans: all.length, collectedThisMonth, paymentsThisMonth, dueThisWeek, dueThisWeekStudents, overdue, overdueStudents, totalBalance };
}

export function listFees(query: FeeQuery): FeePage {
  const everyone = plans();
  const found = filtered(query);
  const pageSize = query.pageSize ?? 10;
  const page = Math.max(1, query.page ?? 1);
  return {
    items: found.slice((page - 1) * pageSize, page * pageSize).map(toRow),
    total: found.length,
    page,
    pageSize,
    summary: summary(everyone, roster().today),
    batches: listBatches().items.map((batch) => ({ id: batch.id, name: batch.name })),
  };
}

export function getFeePlan(studentId: Id): FeePlan {
  const plan = plans().find((item) => item.studentId === studentId);
  if (!plan) throw new ApiError(404, { code: 'FEE_PLAN_NOT_FOUND', message: 'This student has no fee plan. They may have left the batch.' });
  return plan;
}

/** Students whose next instalment is late, for the "remind all overdue" campaign. */
export function overdueStudents(): FeePlan[] {
  return plans().filter((plan) => plan.status === 'overdue');
}

/** Every student with a fee plan, for choosing who a campaign goes to. */
export function planStudents(): FeePlan[] {
  return plans();
}

export function exportFeesCsv(query: FeeQuery): string {
  const header = ['Student', 'Batch', 'Total fee', 'Paid', 'Balance', 'Next instalment', 'Due on', 'Status'];
  const lines = filtered(query).map((plan) => [plan.studentName, plan.batchName, plan.totalFee, plan.paid, plan.balance, plan.next?.amount ?? null, plan.next?.dueOn ?? null, plan.status]);
  return toCsv([header, ...lines]);
}

function invalid(details: Record<string, string[]>): ApiError {
  return new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Please check the highlighted fields.', details });
}

export function recordPayment(studentId: Id, request: RecordPaymentRequest, user: User): FeePlan {
  const plan = getFeePlan(studentId);
  const today = todayIst();
  const details: Record<string, string[]> = {};
  if (!Number.isInteger(request.amount) || request.amount < 1) details.amount = ['Enter the amount in whole rupees.'];
  else if (request.amount > plan.balance) details.amount = [`This is more than the balance of ₹${plan.balance.toLocaleString('en-IN')}.`];
  if (!paymentModes.includes(request.mode)) details.mode = ['Choose how the money was paid.'];
  if (!isRealDate(request.paidOn)) details.paidOn = ['Choose the date of payment.'];
  else if (request.paidOn > today) details.paidOn = ['The payment date cannot be in the future.'];
  else if (request.paidOn < addDays(today, -366)) details.paidOn = ['This date is more than a year ago. Ask the admin to enter it.'];
  if ((request.mode === 'cheque' || request.mode === 'bank-transfer') && request.reference.trim().length < 4) {
    details.reference = [request.mode === 'cheque' ? 'Enter the cheque number.' : 'Enter the bank reference.'];
  }
  if (Object.keys(details).length > 0) throw invalid(details);

  const year = request.paidOn.slice(0, 4);
  const recorded = Object.values(crm().fees.payments).flat().filter((payment) => payment.receiptNo.startsWith(`R-${year}-`)).length;
  const sequence = (roster().receiptsByYear.get(year) ?? 0) + recorded + 1;
  const payment: FeePayment = {
    receiptNo: `R-${year}-${String(sequence).padStart(4, '0')}`,
    amount: request.amount,
    paidOn: request.paidOn,
    mode: request.mode,
    recordedBy: user.name,
  };
  if (request.reference.trim()) payment.reference = request.reference.trim();
  crm().fees.payments[studentId] = [...(crm().fees.payments[studentId] ?? []), payment];
  persistCrm();
  return getFeePlan(studentId);
}
