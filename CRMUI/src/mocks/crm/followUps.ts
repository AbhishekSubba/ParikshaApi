import { ApiError } from '@/api/errors';
import { isOpenStage } from '@/config/crm';
import { addDays, istDay, mondayOf } from '@/lib/ist';
import type { FollowUp, FollowUpBoard, FollowUpKind, FollowUpQuery, Id, LeadEvent, ScheduleFollowUpRequest, User } from '@/types';
import { istAt } from '../dates';
import { todayIst } from '../admin/dates';
import { allLeads, findLead, interestOf } from './leadData';
import { staffNameOf } from './staff';
import { crm, persistCrm } from './store';

interface Seed {
  lead: string;
  /** Days from today. Negative is the past. */
  day: number;
  hour: number;
  minute: number;
  kind: FollowUpKind;
  done: boolean;
  note: string;
}

const F = (lead: string, day: number, hour: number, minute: number, kind: FollowUpKind, done: boolean, note: string): Seed => ({ lead, day, hour, minute, kind, done, note });

/** A busy week for two counsellors: some late, some today, some still ahead, and a few already done. */
const seeds: Seed[] = [
  // Late
  F('Varun Shetty', -2, 18, 0, 'chat', false, 'Parents want a demo class on a weekend.'),
  F('Simran Kaur', -3, 11, 0, 'call', false, 'Asked us to call after 11 am about the Delhi batch.'),
  F('Aditya Singh', -2, 10, 30, 'call', false, 'Asked to call after 10 am. Wants the fee in instalments.'),
  F('Faisal Ansari', -1, 17, 0, 'call', false, 'Wants to know the SSC batch timings before his office hours.'),
  // Today
  F('Rohan Mehta', 0, 16, 0, 'call', false, 'Interested in the Pune morning batch. Send the fee sheet.'),
  F('Vivaan Reddy', 0, 17, 0, 'demo-class', false, 'Demo class, JEE 2027 morning batch, Room 3.'),
  F('Meera Das', 0, 15, 0, 'call', false, 'Check if she has decided on the Delhi batch.'),
  F('Sahil Arora', 0, 19, 30, 'call', false, 'Comparing with another coaching centre. Follow up on the offer.'),
  F('Ananya Gupta', 0, 18, 30, 'chat', false, 'Needs the scholarship test date.'),
  F('Priya Nair', 0, 9, 30, 'call', true, 'Confirmed she will visit tomorrow.'),
  // Ahead
  F('Priya Nair', 1, 10, 0, 'visit', false, 'Campus visit with her parents.'),
  F('Manav Jain', 1, 14, 0, 'call', false, 'First call. He enquired on the website.'),
  F('Aarush Iyer', 1, 11, 0, 'call', false, 'Asked for a discount. Check with the admin first.'),
  F('Karan Patel', 1, 17, 30, 'chat', false, 'Share the Bank PO test series details.'),
  F('Ishita Joshi', 1, 11, 30, 'demo-class', false, 'Demo class, NEET 2028 weekend batch.'),
  F('Karan Patel', 2, 12, 0, 'call', false, 'Discuss the fee and the next batch start date.'),
  F('Lavanya Reddy', 2, 12, 0, 'call', false, 'Dropper batch timings.'),
  F('Neel Kapoor', 2, 16, 0, 'visit', false, 'Campus visit with his father.'),
  F('Ritvik Sharma', 3, 11, 30, 'demo-class', false, 'Demo class, JEE 2027 evening batch.'),
  F('Isha Kulkarni', 3, 15, 0, 'call', false, 'First call. Enquired through Instagram.'),
  F('Pranav Naidu', 4, 12, 0, 'call', false, 'Scholarship decision pending. Call after the admin replies.'),
  F('Dev Sethi', 4, 16, 30, 'chat', false, 'Share the JEE Advanced test series schedule.'),
  F('Anushka Das', 5, 11, 0, 'demo-class', false, 'Demo class, NEET 2027 batch.'),
  // Done
  F('Ananya Gupta', -3, 11, 0, 'call', true, 'Introduced the NEET 2027 batch.'),
  F('Neel Kapoor', -3, 17, 0, 'visit', true, 'Campus visit. Liked the library.'),
  F('Ishita Rao', -2, 15, 0, 'call', true, 'Sent the fee sheet on WhatsApp.'),
  F('Dev Sethi', -1, 15, 0, 'call', true, 'Spoke to the student. Wants to compare two test series.'),
  F('Mihir Patil', -2, 10, 30, 'call', true, 'Confirmed the demo class.'),
];

function seedId(index: number): Id {
  return `fu-${String(index + 1).padStart(3, '0')}`;
}

interface Row {
  id: Id;
  leadId: Id;
  kind: FollowUpKind;
  dueAt: string;
  note: string;
  done: boolean;
  doneAt?: string;
}

function seedRows(): Row[] {
  const rows: Row[] = [];
  seeds.forEach((seed, index) => {
    const lead = allLeads().find((item) => item.name === seed.lead);
    if (!lead) return;
    const dueAt = istAt(seed.day, seed.hour, seed.minute);
    const row: Row = { id: seedId(index), leadId: lead.id, kind: seed.kind, dueAt, note: seed.note, done: seed.done };
    if (seed.done) row.doneAt = dueAt;
    rows.push(row);
  });
  return rows;
}

let seedCache: Row[] | undefined;

function rows(): Row[] {
  seedCache ??= seedRows();
  const { created, doneAt } = crm().followUps;
  const own: Row[] = created.map((item) => ({ id: item.id, leadId: item.leadId, kind: item.kind, dueAt: item.dueAt, note: item.note, done: item.done }));
  return [...seedCache, ...own].map((row) => {
    const finished = doneAt[row.id];
    return finished ? { ...row, done: true, doneAt: finished } : row;
  });
}

function toFollowUp(row: Row): FollowUp | null {
  const lead = findLead(row.leadId);
  // A lead that was admitted or lost has nothing left to follow up.
  if (!lead || (!isOpenStage(lead.stage) && !row.done)) return null;
  const followUp: FollowUp = {
    id: row.id,
    leadId: lead.id,
    leadName: lead.name,
    interest: interestOf(lead),
    kind: row.kind,
    dueAt: row.dueAt,
    note: row.note,
    done: row.done,
    counsellorId: lead.counsellorId,
    counsellorName: staffNameOf(lead.counsellorId),
  };
  if (row.doneAt) followUp.doneAt = row.doneAt;
  return followUp;
}

function allFollowUps(): FollowUp[] {
  return rows()
    .map(toFollowUp)
    .filter((item): item is FollowUp => item !== null);
}

/** The nearest follow-up of a lead that is still open, or null. */
export function nextFollowUpOf(leadId: Id): FollowUp | null {
  const open = allFollowUps()
    .filter((item) => item.leadId === leadId && !item.done)
    .sort((a, b) => a.dueAt.localeCompare(b.dueAt));
  return open[0] ?? null;
}

/** The next open follow-up time for every lead that has one. */
export function nextFollowUpTimes(): Map<Id, string> {
  const times = new Map<Id, string>();
  for (const item of allFollowUps().sort((a, b) => a.dueAt.localeCompare(b.dueAt))) {
    if (!item.done && !times.has(item.leadId)) times.set(item.leadId, item.dueAt);
  }
  return times;
}

export function getFollowUps(query: FollowUpQuery): FollowUpBoard {
  const today = todayIst();
  const weekStart = mondayOf(query.weekStart ?? today);
  const weekEnd = addDays(weekStart, 6);
  const mine = allFollowUps().filter((item) => !query.counsellorId || item.counsellorId === query.counsellorId);

  const week = mine.filter((item) => {
    const day = istDay(item.dueAt);
    return day >= weekStart && day <= weekEnd;
  });
  const open = mine.filter((item) => !item.done);
  const overdue = open.filter((item) => istDay(item.dueAt) < today).sort((a, b) => a.dueAt.localeCompare(b.dueAt));
  const dueToday = open.filter((item) => istDay(item.dueAt) === today).sort((a, b) => a.dueAt.localeCompare(b.dueAt));

  return {
    weekStart,
    weekEnd,
    week: week.sort((a, b) => a.dueAt.localeCompare(b.dueAt)),
    attention: [...overdue, ...dueToday],
    counts: { overdue: overdue.length, dueToday: dueToday.length, thisWeek: week.length },
  };
}

function invalid(details: Record<string, string[]>): ApiError {
  return new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Please check the highlighted fields.', details });
}

function addEvent(event: Omit<LeadEvent, 'id'>): LeadEvent {
  const list = crm().events[event.leadId] ?? [];
  const saved: LeadEvent = { ...event, id: `evt-new-${event.leadId}-${list.length + 1}` };
  crm().events[event.leadId] = [...list, saved];
  return saved;
}

export function scheduleFollowUp(leadId: Id, request: ScheduleFollowUpRequest, user: User): FollowUp {
  const lead = findLead(leadId);
  if (!lead) throw new ApiError(404, { code: 'LEAD_NOT_FOUND', message: 'This lead is no longer on the list.' });
  if (!isOpenStage(lead.stage)) throw new ApiError(409, { code: 'LEAD_CLOSED', message: 'This lead is already closed. Reopen it to schedule a follow-up.' });
  const due = new Date(request.dueAt);
  if (Number.isNaN(due.getTime())) throw invalid({ dueAt: ['Choose a date and time.'] });
  if (due.getTime() < Date.now() - 5 * 60_000) throw invalid({ dueAt: ['Choose a time that has not passed.'] });
  if (request.note.trim().length > 300) throw invalid({ note: ['Keep the note under 300 characters.'] });

  const id: Id = `fu-new-${String(crm().followUps.created.length + 1).padStart(3, '0')}`;
  const saved: FollowUp = {
    id,
    leadId,
    leadName: lead.name,
    interest: interestOf(lead),
    kind: request.kind,
    dueAt: due.toISOString(),
    note: request.note.trim(),
    done: false,
    counsellorId: lead.counsellorId,
    counsellorName: staffNameOf(lead.counsellorId),
  };
  crm().followUps.created.push(saved);
  addEvent({ leadId, code: 'follow-up-scheduled', params: { kind: request.kind, at: saved.dueAt }, at: new Date().toISOString(), byName: user.name, ...(saved.note ? { text: saved.note } : {}) });
  persistCrm();
  return saved;
}

export function completeFollowUp(id: Id, user: User): FollowUp {
  const found = allFollowUps().find((item) => item.id === id);
  if (!found) throw new ApiError(404, { code: 'FOLLOW_UP_NOT_FOUND', message: 'This follow-up is no longer on the list.' });
  if (found.done) return found;
  const now = new Date().toISOString();
  crm().followUps.doneAt[id] = now;
  addEvent({ leadId: found.leadId, code: 'follow-up-done', params: { kind: found.kind }, at: now, byName: user.name });
  persistCrm();
  return { ...found, done: true, doneAt: now };
}

export { addEvent as addLeadEventRecord };
