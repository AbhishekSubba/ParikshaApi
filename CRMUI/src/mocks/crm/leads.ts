import { ApiError } from '@/api/errors';
import { getProgram, isOpenStage, leadSources, leadStages, MAX_QUOTE_INSTALMENTS, MAX_SCHOLARSHIP_PERCENT } from '@/config/crm';
import { formatINR } from '@/lib/format';
import { isGmail } from '@/lib/gmail';
import { istDay, fromLocalInput } from '@/lib/ist';
import { payableFee } from '@/lib/quote';
import { fillTemplate } from '@/lib/templates';
import type {
  AddLeadEventRequest,
  CreateLeadRequest,
  Id,
  LeadCounts,
  LeadDetail,
  LeadEvent,
  LeadList,
  LeadQuery,
  LeadStage,
  LeadSummary,
  MoveLeadRequest,
  SendLeadWhatsAppRequest,
  UpdateQuoteRequest,
  User,
} from '@/types';
import { todayIst } from '../admin/dates';
import { addLeadEventRecord, nextFollowUpOf, nextFollowUpTimes, scheduleFollowUp } from './followUps';
import { allLeads, defaultTerms, eventsOf, findLead, nextLeadId, quoteOf, summaryOf } from './leadData';
import { findTemplate, recordTemplateUse } from './whatsapp';
import { crm, persistCrm, type LeadRecord } from './store';

function invalid(details: Record<string, string[]>): ApiError {
  return new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Please check the highlighted fields.', details });
}

function notFound(): ApiError {
  return new ApiError(404, { code: 'LEAD_NOT_FOUND', message: 'This lead is no longer on the list.' });
}

function mustFind(id: Id): LeadRecord {
  const record = findLead(id);
  if (!record) throw notFound();
  return record;
}

function summaries(): LeadSummary[] {
  const times = nextFollowUpTimes();
  return allLeads().map((record) => summaryOf(record, isOpenStage(record.stage) ? (times.get(record.id) ?? null) : null));
}

/** Late and due-today leads first, then the ones with a later follow-up, then the ones with none. Newest first within each group. */
function byUrgency(a: LeadSummary, b: LeadSummary): number {
  if (a.nextFollowUpAt && b.nextFollowUpAt) return a.nextFollowUpAt.localeCompare(b.nextFollowUpAt);
  if (a.nextFollowUpAt) return -1;
  if (b.nextFollowUpAt) return 1;
  return b.createdAt.localeCompare(a.createdAt);
}

function isDue(lead: LeadSummary, today: string): boolean {
  return lead.nextFollowUpAt !== null && istDay(lead.nextFollowUpAt) <= today;
}

export function listLeads(query: LeadQuery): LeadList {
  const today = todayIst();
  const search = (query.search ?? '').trim().toLowerCase();
  const digits = search.replace(/\D/g, '');
  const phones = new Map(allLeads().map((record) => [record.id, record.phone]));

  const matching = summaries().filter((lead) => {
    if (query.counsellorId && lead.counsellorId !== query.counsellorId) return false;
    if (query.exam && lead.exam !== query.exam) return false;
    if (query.source && lead.source !== query.source) return false;
    if (search) {
      const byName = lead.name.toLowerCase().includes(search);
      const byPhone = digits.length >= 3 && (phones.get(lead.id) ?? '').includes(digits);
      if (!byName && !byPhone) return false;
    }
    return true;
  });

  // The "follow-up due" chip shows how many there are, so it counts before it filters.
  const followUpDue = matching.filter((lead) => isDue(lead, today)).length;
  const items = (query.followUpDue ? matching.filter((lead) => isDue(lead, today)) : matching).sort(byUrgency);

  const byStage = Object.fromEntries(leadStages.map((stage) => [stage, 0])) as Record<LeadStage, number>;
  for (const lead of items) byStage[lead.stage] += 1;
  const open = items.filter((lead) => isOpenStage(lead.stage));
  const counts: LeadCounts = {
    byStage,
    open: open.length,
    potentialFees: open.reduce((sum, lead) => sum + lead.payable, 0),
    followUpDue,
  };
  return { items, counts };
}

function detailOf(record: LeadRecord): LeadDetail {
  const next = isOpenStage(record.stage) ? nextFollowUpOf(record.id) : null;
  const detail: LeadDetail = {
    ...summaryOf(record, next?.dueAt ?? null),
    city: record.city,
    whatsappOptIn: record.whatsappOptIn,
    quote: quoteOf(record),
    nextFollowUp: next,
  };
  if (record.email) detail.email = record.email;
  if (record.parentName) detail.parentName = record.parentName;
  if (record.preferredBatch) detail.preferredBatch = record.preferredBatch;
  if (record.referredBy) detail.referredBy = record.referredBy;
  return detail;
}

export function getLead(id: Id): LeadDetail {
  return detailOf(mustFind(id));
}

export function listEvents(id: Id): LeadEvent[] {
  return eventsOf(mustFind(id));
}

/** The full number. The real API writes down who looked, because a phone number is personal data. */
export function revealPhone(id: Id): string {
  return mustFind(id).phone;
}

// ------------------------------------------------------------------ Changes

function logEvent(event: Omit<LeadEvent, 'id'>): LeadEvent {
  return addLeadEventRecord(event);
}

export function createLead(request: CreateLeadRequest, user: User): LeadDetail {
  const details: Record<string, string[]> = {};
  const name = request.name.trim();
  const phone = request.phone.replace(/\D/g, '').slice(-10);
  if (name.length < 2) details.name = ['Enter the name of the student or the parent.'];
  if (!/^[6-9]\d{9}$/.test(phone)) details.phone = ['Enter a 10-digit mobile number that starts with 6, 7, 8 or 9.'];
  else {
    const same = allLeads().find((record) => record.phone === phone);
    if (same) details.phone = [`A lead with this number already exists: ${same.name}.`];
  }
  if (request.email.trim() && !isGmail(request.email.trim()) && !/^[^@\s]+@[^@\s]+\.[^@\s]+$/.test(request.email.trim())) details.email = ['Enter a valid email address.'];
  if (request.courseFee < 1000 || request.courseFee > 500000) details.courseFee = ['Enter a fee between ₹1,000 and ₹5,00,000.'];
  if (!leadSources.includes(request.source)) details.source = ['Choose where the lead came from.'];
  const counsellor = request.counsellorId;
  if (!counsellor) details.counsellorId = ['Choose who will look after this lead.'];
  let followUpAt: string | null = null;
  if (request.followUpAt) {
    followUpAt = fromLocalInput(request.followUpAt);
    if (!followUpAt) details.followUpAt = ['Choose a date and time.'];
    else if (new Date(followUpAt).getTime() < Date.now() - 5 * 60_000) details.followUpAt = ['Choose a time that has not passed.'];
  }
  if (Object.keys(details).length > 0) throw invalid(details);

  const program = getProgram(request.programId);
  const terms = defaultTerms(payableFee(request.courseFee, 0));
  const record: LeadRecord = {
    id: nextLeadId(),
    name,
    phone,
    city: request.city.trim(),
    whatsappOptIn: request.whatsappOptIn,
    programId: request.programId,
    targetYear: program.yearly ? request.targetYear : null,
    level: request.level,
    source: request.source,
    stage: 'new',
    courseFee: request.courseFee,
    scholarshipPercent: 0,
    admissionPayment: terms.admissionPayment,
    instalmentCount: terms.instalmentCount,
    counsellorId: counsellor,
    createdAt: new Date().toISOString(),
  };
  if (request.email.trim()) record.email = request.email.trim().toLowerCase();
  if (request.parentName.trim()) record.parentName = request.parentName.trim();
  if (request.preferredBatch.trim()) record.preferredBatch = request.preferredBatch.trim();
  if (request.source === 'referral' && request.referredBy.trim()) record.referredBy = request.referredBy.trim();
  crm().leads.created.unshift(record);
  logEvent({ leadId: record.id, code: 'created', params: record.referredBy ? { source: record.source, referredBy: record.referredBy } : { source: record.source }, at: record.createdAt, byName: user.name });
  persistCrm();

  if (followUpAt) scheduleFollowUp(record.id, { kind: 'call', dueAt: followUpAt, note: '' }, user);
  return detailOf(record);
}

export function moveLead(id: Id, request: MoveLeadRequest, user: User): LeadSummary {
  const record = mustFind(id);
  if (!leadStages.includes(request.stage)) throw invalid({ stage: ['Choose a stage.'] });
  if (record.stage === request.stage) return summaryOf(record, nextFollowUpOf(id)?.dueAt ?? null);
  if (record.stage === 'admitted') {
    throw new ApiError(409, { code: 'ALREADY_ADMITTED', message: 'This student has joined. Their fees are on the Fees screen.' });
  }
  if (request.stage === 'lost' && !request.lostReason) throw invalid({ lostReason: ['Say why the lead was lost.'] });
  if (request.stage === 'lost' && request.lostReason === 'other' && !(request.lostNote ?? '').trim()) {
    throw invalid({ lostNote: ['Write a few words about the reason.'] });
  }

  const from = record.stage;
  crm().leads.edited[id] = {
    ...crm().leads.edited[id],
    stage: request.stage,
    lostReason: request.stage === 'lost' ? (request.lostReason ?? 'other') : null,
    lostNote: request.stage === 'lost' && request.lostNote?.trim() ? request.lostNote.trim() : null,
  };
  const params: Record<string, string | number> = { from, to: request.stage };
  if (request.stage === 'lost' && request.lostReason) params.reason = request.lostReason;
  logEvent({
    leadId: id,
    code: 'stage-changed',
    params,
    ...(request.stage === 'lost' && request.lostNote?.trim() ? { text: request.lostNote.trim() } : {}),
    at: new Date().toISOString(),
    byName: user.name,
  });
  persistCrm();
  const updated = mustFind(id);
  return summaryOf(updated, isOpenStage(updated.stage) ? (nextFollowUpOf(id)?.dueAt ?? null) : null);
}

export function updateQuote(id: Id, request: UpdateQuoteRequest, user: User): LeadDetail {
  const record = mustFind(id);
  const details: Record<string, string[]> = {};
  if (!Number.isFinite(request.courseFee) || request.courseFee < 1000 || request.courseFee > 500000) details.courseFee = ['Enter a fee between ₹1,000 and ₹5,00,000.'];
  if (!Number.isFinite(request.scholarshipPercent) || request.scholarshipPercent < 0 || request.scholarshipPercent > MAX_SCHOLARSHIP_PERCENT) {
    details.scholarshipPercent = [`A scholarship can be 0 to ${MAX_SCHOLARSHIP_PERCENT} percent.`];
  }
  if (!Number.isInteger(request.instalmentCount) || request.instalmentCount < 1 || request.instalmentCount > MAX_QUOTE_INSTALMENTS) {
    details.instalmentCount = [`Choose 1 to ${MAX_QUOTE_INSTALMENTS} payments.`];
  }
  const payable = payableFee(request.courseFee, request.scholarshipPercent);
  if (request.instalmentCount > 1 && (request.admissionPayment < 1 || request.admissionPayment >= payable)) {
    details.admissionPayment = ['The first payment must be more than zero and less than the fee to pay.'];
  }
  if (Object.keys(details).length > 0) throw invalid(details);

  crm().leads.edited[id] = {
    ...crm().leads.edited[id],
    courseFee: request.courseFee,
    scholarshipPercent: request.scholarshipPercent,
    instalmentCount: request.instalmentCount,
    admissionPayment: request.instalmentCount === 1 ? payable : request.admissionPayment,
  };
  logEvent({ leadId: id, code: 'quote-updated', params: { payable }, at: new Date().toISOString(), byName: user.name });
  persistCrm();
  return detailOf(mustFind(record.id));
}

export function addEvent(id: Id, request: AddLeadEventRequest, user: User): LeadEvent {
  mustFind(id);
  const text = request.text.trim();
  if (text.length < 3) throw invalid({ text: ['Write a few words.'] });
  if (text.length > 600) throw invalid({ text: ['Keep it under 600 characters.'] });
  let saved: LeadEvent;
  if (request.kind === 'note') {
    saved = logEvent({ leadId: id, code: 'note', params: {}, text, at: new Date().toISOString(), byName: user.name });
  } else {
    if (!Number.isFinite(request.minutes) || request.minutes < 0 || request.minutes > 180) throw invalid({ minutes: ['Enter the minutes, from 0 to 180.'] });
    saved = logEvent({ leadId: id, code: 'call', params: { outcome: request.outcome, minutes: Math.round(request.minutes) }, text, at: new Date().toISOString(), byName: user.name });
  }
  persistCrm();
  return saved;
}

export function sendWhatsApp(id: Id, request: SendLeadWhatsAppRequest, user: User): LeadEvent {
  const record = mustFind(id);
  const template = findTemplate(request.templateId);
  if (!template) throw new ApiError(404, { code: 'TEMPLATE_NOT_FOUND', message: 'This template is no longer available.' });
  if (template.status !== 'approved') {
    throw new ApiError(409, { code: 'TEMPLATE_NOT_APPROVED', message: 'WhatsApp has not approved this template yet.' });
  }
  if (!record.whatsappOptIn) {
    throw new ApiError(409, { code: 'NO_CONSENT', message: 'This family has not agreed to WhatsApp messages. Call them instead.' });
  }
  const quote = quoteOf(record);
  const next = nextFollowUpOf(id);
  const message = fillTemplate(template.body, {
    'Student name': record.name,
    Amount: formatINR(quote.payable),
    'Batch name': record.preferredBatch ?? getProgram(record.programId).label,
    ...(next ? { 'Due date': istDay(next.dueAt) } : {}),
  });
  const saved = logEvent({ leadId: id, code: 'whatsapp-sent', params: { template: template.name }, text: message, at: new Date().toISOString(), byName: user.name });
  recordTemplateUse(template.id);
  persistCrm();
  return saved;
}
