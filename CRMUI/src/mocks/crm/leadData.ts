import { getProgram } from '@/config/crm';
import { getExamPreset } from '@/config/exams';
import { maskPhone } from '@/lib/format';
import { payableFee, quoteSchedule } from '@/lib/quote';
import type { ExamId, FeeQuote, Id, LeadEvent, LeadInterest, LeadLevel, LeadSource, LeadStage, LeadSummary, LostReason } from '@/types';
import { istAt } from '../dates';
import { mix, pick } from '../papers/helpers';
import { todayIst } from '../admin/dates';
import { crm, type LeadRecord } from './store';
import { staffNameOf } from './staff';

interface Seed {
  name: string;
  program: ExamId;
  year: number | null;
  level: LeadLevel;
  source: LeadSource;
  fee: number;
  scholarship: number;
  stage: LeadStage;
  city: string;
  /** Days since the lead was created. */
  ago: number;
  referredBy?: string;
  parent?: string;
  preferred?: string;
  admission?: number;
  lostReason?: LostReason;
  lostNote?: string;
}

const KAVITA = 'stf-004';
const SURESH = 'stf-005';

/** JEE, UPSC and banking leads go to Kavita. NEET and SSC leads go to Suresh. */
function counsellorFor(program: ExamId): Id {
  const family = getExamPreset(program).family;
  return family === 'neet' || family === 'ssc' ? SURESH : KAVITA;
}

const S = (
  name: string,
  program: ExamId,
  year: number | null,
  level: LeadLevel,
  source: LeadSource,
  fee: number,
  scholarship: number,
  stage: LeadStage,
  city: string,
  ago: number,
  extra: Partial<Seed> = {},
): Seed => ({ name, program, year, level, source, fee, scholarship, stage, city, ago, ...extra });

/** Thirty-seven leads: eight new, nine contacted, six with a demo booked, four in talks, seven admitted, three lost. */
const seeds: Seed[] = [
  S('Rohan Mehta', 'jee-main', 2028, 'class-11', 'instagram', 120000, 0, 'new', 'Pune', 1, { preferred: 'Morning, Mon–Sat' }),
  S('Priya Nair', 'neet-ug', 2027, 'dropper', 'walk-in', 95000, 0, 'new', 'Hyderabad', 2),
  S('Aditya Singh', 'ssc-cgl', null, 'graduate', 'website', 18000, 0, 'new', 'Lucknow', 4),
  S('Manav Jain', 'jee-main', 2028, 'class-11', 'google', 120000, 0, 'new', 'Delhi', 1),
  S('Isha Kulkarni', 'neet-ug', 2028, 'class-11', 'instagram', 95000, 0, 'new', 'Pune', 2),
  S('Tara Menon', 'jee-main', 2029, 'class-11', 'facebook', 120000, 0, 'new', 'Pune', 1),
  S('Yash Bhatt', 'upsc-prelims', 2028, 'graduate', 'website', 72000, 0, 'new', 'Delhi', 1),
  S('Zoya Khan', 'ssc-cgl', null, 'graduate', 'facebook', 18000, 0, 'new', 'Lucknow', 1),

  S('Ananya Gupta', 'neet-ug', 2027, 'class-12', 'referral', 95000, 0, 'contacted', 'Ahmedabad', 6, { referredBy: 'Diya Patel' }),
  S('Karan Patel', 'bank-po', null, 'graduate', 'facebook', 14500, 0, 'contacted', 'Delhi', 5),
  S('Simran Kaur', 'upsc-prelims', 2028, 'graduate', 'google', 65000, 0, 'contacted', 'Delhi', 7),
  S('Varun Shetty', 'jee-main', 2028, 'class-11', 'instagram', 120000, 0, 'contacted', 'Pune', 6),
  S('Ishita Rao', 'neet-ug', 2028, 'class-11', 'walk-in', 95000, 5, 'contacted', 'Hyderabad', 8),
  S('Dev Sethi', 'jee-advanced', 2027, 'class-12', 'referral', 135000, 0, 'contacted', 'Delhi', 5, { referredBy: 'Omkar Jadhav' }),
  S('Nikita Bansal', 'upsc-prelims', 2027, 'graduate', 'instagram', 72000, 0, 'contacted', 'Delhi', 9),
  S('Faisal Ansari', 'ssc-cgl', null, 'graduate', 'walk-in', 18000, 0, 'contacted', 'Lucknow', 4),
  S('Lavanya Reddy', 'neet-ug', 2027, 'dropper', 'google', 95000, 0, 'contacted', 'Hyderabad', 6),

  S('Vivaan Reddy', 'jee-main', 2027, 'class-12', 'referral', 120000, 10, 'demo-booked', 'Pune', 4, {
    referredBy: 'Kabir Malhotra',
    parent: 'Mr. Suresh Reddy',
    preferred: 'Morning, Mon–Sat',
    admission: 40000,
  }),
  S('Ishita Joshi', 'neet-ug', 2028, 'class-11', 'instagram', 95000, 0, 'demo-booked', 'Ahmedabad', 7),
  S('Neel Kapoor', 'jee-main', 2028, 'class-11', 'walk-in', 120000, 0, 'demo-booked', 'Delhi', 9),
  S('Ritvik Sharma', 'jee-main', 2027, 'class-12', 'website', 120000, 0, 'demo-booked', 'Delhi', 6),
  S('Anushka Das', 'neet-ug', 2027, 'class-12', 'facebook', 95000, 10, 'demo-booked', 'Hyderabad', 8),
  S('Mihir Patil', 'jee-main', 2028, 'class-11', 'referral', 120000, 0, 'demo-booked', 'Pune', 10, { referredBy: 'Tanvi Kulkarni' }),

  S('Aarush Iyer', 'jee-main', 2027, 'dropper', 'walk-in', 135000, 0, 'negotiation', 'Pune', 12),
  S('Meera Das', 'upsc-prelims', 2027, 'graduate', 'referral', 72000, 0, 'negotiation', 'Delhi', 11, { referredBy: 'Pooja Yadav' }),
  S('Sahil Arora', 'bank-po', null, 'graduate', 'google', 14500, 0, 'negotiation', 'Delhi', 10),
  S('Pranav Naidu', 'neet-ug', 2027, 'dropper', 'instagram', 125000, 10, 'negotiation', 'Hyderabad', 13),

  S('Kabir Malhotra', 'jee-main', 2027, 'class-12', 'referral', 120000, 0, 'admitted', 'Delhi', 40),
  S('Diya Chawla', 'neet-ug', 2027, 'class-12', 'walk-in', 95000, 0, 'admitted', 'Ahmedabad', 35),
  S('Tanya Arora', 'jee-main', 2027, 'class-12', 'instagram', 120000, 5, 'admitted', 'Delhi', 28),
  S('Harshit Jain', 'upsc-prelims', 2027, 'graduate', 'website', 72000, 0, 'admitted', 'Delhi', 25),
  S('Sana Qureshi', 'ssc-cgl', null, 'graduate', 'walk-in', 18000, 0, 'admitted', 'Lucknow', 22),
  S('Dhruv Pillai', 'neet-ug', 2027, 'dropper', 'google', 125000, 0, 'admitted', 'Hyderabad', 30),
  S('Aisha Siddiqui', 'bank-po', null, 'graduate', 'referral', 14500, 0, 'admitted', 'Lucknow', 18, { referredBy: 'Mohammed Faizan' }),

  S('Harsh Vora', 'ssc-cgl', null, 'graduate', 'website', 18000, 0, 'lost', 'Lucknow', 20, { lostReason: 'another-institute', lostNote: 'Joined another institute near his home.' }),
  S('Pallavi Kale', 'jee-main', 2028, 'class-11', 'facebook', 120000, 0, 'lost', 'Pune', 16, { lostReason: 'fees-too-high' }),
  S('Rehan Sheikh', 'neet-ug', 2027, 'dropper', 'instagram', 95000, 0, 'lost', 'Ahmedabad', 24, { lostReason: 'moved-city', lostNote: 'The family is moving to Kota.' }),
];

/** The first payment and the number of parts a quote starts with, unless the seed says otherwise. */
export function defaultTerms(payable: number): { admissionPayment: number; instalmentCount: number } {
  if (payable < 20000) return { admissionPayment: payable, instalmentCount: 1 };
  if (payable < 60000) return { admissionPayment: Math.round((payable * 0.5) / 500) * 500, instalmentCount: 2 };
  return { admissionPayment: Math.round((payable * 0.4) / 1000) * 1000, instalmentCount: 3 };
}

const leadId = (n: number): Id => `lead-${String(n).padStart(3, '0')}`;

let baseRecords: LeadRecord[] | undefined;

function buildBase(): LeadRecord[] {
  return seeds.map((seed, index) => {
    const payable = payableFee(seed.fee, seed.scholarship);
    const terms = defaultTerms(payable);
    const [first = 'x', last = 'y'] = seed.name.toLowerCase().split(' ');
    const record: LeadRecord = {
      id: leadId(index + 1),
      name: seed.name,
      phone: `${pick(['98', '97', '99', '96', '90', '94', '93', '88'], mix(index, 3))}${String(10000000 + (mix(index, 5) % 90000000))}`,
      city: seed.city,
      whatsappOptIn: seed.name === 'Vivaan Reddy' || mix(index, 9) % 9 !== 0,
      programId: seed.program,
      targetYear: seed.year,
      level: seed.level,
      source: seed.source,
      stage: seed.stage,
      courseFee: seed.fee,
      scholarshipPercent: seed.scholarship,
      admissionPayment: seed.admission ?? terms.admissionPayment,
      instalmentCount: terms.instalmentCount,
      counsellorId: counsellorFor(seed.program),
      createdAt: istAt(-seed.ago, 9 + (mix(index, 11) % 9), mix(index, 13) % 60),
    };
    if (mix(index, 15) % 3 !== 0) record.email = `${first}.${last}${10 + (mix(index, 17) % 89)}@gmail.com`;
    if (seed.parent) record.parentName = seed.parent;
    if (seed.preferred) record.preferredBatch = seed.preferred;
    if (seed.referredBy) record.referredBy = seed.referredBy;
    if (seed.lostReason) record.lostReason = seed.lostReason;
    if (seed.lostNote) record.lostNote = seed.lostNote;
    return record;
  });
}

function base(): LeadRecord[] {
  baseRecords ??= buildBase();
  return baseRecords;
}

function withChanges(record: LeadRecord): LeadRecord {
  const changes = crm().leads.edited[record.id];
  if (!changes) return record;
  const { lostReason, lostNote, ...rest } = changes;
  const merged: LeadRecord = { ...record, ...rest };
  if (lostReason === null) delete merged.lostReason;
  else if (lostReason !== undefined) merged.lostReason = lostReason;
  if (lostNote === null) delete merged.lostNote;
  else if (lostNote !== undefined) merged.lostNote = lostNote;
  return merged;
}

/** Every lead, with the changes made in this browser applied. */
export function allLeads(): LeadRecord[] {
  return [...crm().leads.created, ...base()].map(withChanges);
}

export function findLead(id: Id): LeadRecord | undefined {
  return allLeads().find((lead) => lead.id === id);
}

export function nextLeadId(): Id {
  return leadId(base().length + crm().leads.created.length + 1);
}

export function interestOf(record: LeadRecord): LeadInterest {
  return { programId: record.programId, targetYear: record.targetYear, level: record.level };
}

export function quoteOf(record: LeadRecord): FeeQuote {
  const payable = payableFee(record.courseFee, record.scholarshipPercent);
  const admissionPayment = record.instalmentCount <= 1 ? payable : Math.min(record.admissionPayment, payable);
  return {
    courseFee: record.courseFee,
    scholarshipPercent: record.scholarshipPercent,
    payable,
    admissionPayment,
    instalmentCount: record.instalmentCount,
    schedule: quoteSchedule(payable, admissionPayment, record.instalmentCount, todayIst()),
  };
}

/** The part of a lead the board and the table show. `nextFollowUpAt` comes from the follow-up list. */
export function summaryOf(record: LeadRecord, nextFollowUpAt: string | null): LeadSummary {
  const summary: LeadSummary = {
    id: record.id,
    name: record.name,
    phoneMasked: maskPhone(record.phone),
    interest: interestOf(record),
    exam: getProgram(record.programId).family,
    source: record.source,
    stage: record.stage,
    payable: payableFee(record.courseFee, record.scholarshipPercent),
    counsellorId: record.counsellorId,
    counsellorName: staffNameOf(record.counsellorId),
    nextFollowUpAt,
    createdAt: record.createdAt,
  };
  if (record.lostReason) summary.lostReason = record.lostReason;
  if (record.lostNote) summary.lostNote = record.lostNote;
  return summary;
}

// ------------------------------------------------------------------ Timeline

const notePool = [
  'Scored well in the last school-level mock. Strong in maths, weaker in physics.',
  'Parents prefer a batch close to home. Shared the Pune and Delhi timings.',
  'Asked about hostel and mess. Sent the nearby options.',
  'Student is also looking at an online course. Explained the weekly doubt classes.',
  'Wants to see the faculty before deciding. Booked a visit.',
  'Father works night shifts. Best time to call is after 11 am.',
];

const callPool = [
  'Spoke to the parent. Shared the batch timings and the fee structure.',
  'Student answered. Interested, wants to talk to the family first.',
  'Parent asked about instalments and the scholarship test.',
  'Short call. Asked us to call back in the evening.',
];

const stageOrder: LeadStage[] = ['new', 'contacted', 'demo-booked', 'negotiation', 'admitted'];

function seedEvents(record: LeadRecord, index: number): LeadEvent[] {
  const by = staffNameOf(record.counsellorId);
  const events: LeadEvent[] = [];
  const created = new Date(record.createdAt).getTime();
  const at = (days: number, hour: number, minute: number): string => {
    const wanted = new Date(created + days * 86_400_000);
    const day = wanted.toISOString().slice(0, 10);
    const today = todayIst();
    // Never later than now: a lead created today only has events from today.
    const iso = new Date(`${day > today ? today : day}T00:00:00Z`).getTime();
    return new Date(iso + (hour * 60 + minute) * 60_000 - 330 * 60_000).toISOString();
  };
  const push = (event: Omit<LeadEvent, 'id' | 'leadId' | 'byName'>): void => {
    events.push({ ...event, id: `evt-${record.id}-${events.length + 1}`, leadId: record.id, byName: by });
  };

  if (record.name === 'Vivaan Reddy') {
    // The timeline on the design board.
    const vivaan = (daysAgo: number, hour: number, minute: number): string => istAt(-daysAgo, hour, minute);
    const items: Omit<LeadEvent, 'id' | 'leadId' | 'byName'>[] = [
      { code: 'created', params: { source: 'referral', referredBy: 'Kabir Malhotra' }, at: vivaan(4, 11, 5) },
      { code: 'note', params: {}, text: 'Scored 82 percentile in the last school-level mock. Strong in maths, weaker in physics.', at: vivaan(3, 16, 10) },
      { code: 'stage-changed', params: { from: 'new', to: 'contacted' }, at: vivaan(3, 16, 30) },
      { code: 'call', params: { outcome: 'spoke', minutes: 8 }, text: 'Parent wants a morning batch and asked about instalments. Shared the fee structure.', at: vivaan(1, 18, 30) },
      { code: 'whatsapp-sent', params: { template: 'Demo class confirmation' }, text: 'Delivered and read. Parent replied "Thank you, we will come."', at: vivaan(1, 18, 45) },
      { code: 'stage-changed', params: { from: 'contacted', to: 'demo-booked' }, text: 'Demo class booked for 5:00 pm.', at: vivaan(0, 10, 20) },
    ];
    items.forEach(push);
    return events.reverse();
  }

  push({ code: 'created', params: record.referredBy ? { source: record.source, referredBy: record.referredBy } : { source: record.source }, at: record.createdAt });
  const reached = record.stage === 'lost' ? 1 + (mix(index, 19) % 3) : stageOrder.indexOf(record.stage);
  for (let step = 1; step <= reached; step += 1) {
    const from = stageOrder[step - 1] ?? 'new';
    const to = stageOrder[step] ?? 'contacted';
    if (step === 1) {
      push({ code: 'call', params: { outcome: 'spoke', minutes: 3 + (mix(index, 21) % 9) }, text: pick(callPool, mix(index, 23)), at: at(step * 0.5, 11, 15) });
    }
    if (step === 2) push({ code: 'note', params: {}, text: pick(notePool, mix(index, 25)), at: at(step * 0.7, 15, 40) });
    if (step === 2 && record.whatsappOptIn) push({ code: 'whatsapp-sent', params: { template: 'Demo class confirmation' }, text: 'Delivered and read.', at: at(step * 0.7, 16, 5) });
    if (step === 3 && record.whatsappOptIn) push({ code: 'whatsapp-sent', params: { template: 'Fee quote and instalments' }, text: 'Delivered.', at: at(step * 0.8, 12, 30) });
    push({ code: 'stage-changed', params: { from, to }, at: at(step, 10 + step, 20) });
  }
  if (record.stage === 'lost') {
    const from = stageOrder[reached] ?? 'contacted';
    push({ code: 'stage-changed', params: { from, to: 'lost', reason: record.lostReason ?? 'other' }, ...(record.lostNote ? { text: record.lostNote } : {}), at: at(reached + 1, 17, 0) });
  }
  return events.sort((a, b) => b.at.localeCompare(a.at));
}

/** The timeline of a lead, newest first: the generated history and what was added in this browser. */
export function eventsOf(record: LeadRecord): LeadEvent[] {
  const index = base().findIndex((item) => item.id === record.id);
  const history = index >= 0 ? seedEvents(record, index) : [];
  const added = crm().events[record.id] ?? [];
  return [...added, ...history].sort((a, b) => b.at.localeCompare(a.at));
}
