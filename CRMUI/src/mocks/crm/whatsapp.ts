import { ApiError } from '@/api/errors';
import { formatDate, formatINR } from '@/lib/format';
import { fillTemplate, templateVariables, unknownVariablesIn, variablesIn } from '@/lib/templates';
import type {
  AudienceOption,
  Campaign,
  CreateCampaignRequest,
  Id,
  ReminderResult,
  SaveTemplateRequest,
  User,
  WhatsAppOverview,
  WhatsAppTemplate,
} from '@/types';
import { allStudents } from '../admin/people';
import { daysFromToday, todayIst } from '../admin/dates';
import { istAt } from '../dates';
import { getFeePlan, overdueStudents, studentOptedIn } from './fees';
import { crm, persistCrm, type StoredTemplate } from './store';

/** WhatsApp usually takes a day or two to approve a template. The demo takes under a minute, so you can try the whole flow. */
const DEMO_APPROVAL_MS = 45_000;

const T = (id: Id, name: string, body: string, status: WhatsAppTemplate['status'], usedCount: number, extra: Partial<StoredTemplate> = {}): StoredTemplate => ({
  id,
  name,
  body,
  variables: variablesIn(body),
  status,
  usedCount,
  ...extra,
});

function seedTemplates(): StoredTemplate[] {
  return [
    T(
      'tpl-fee-reminder',
      'Fee reminder',
      'Hello [Student name], your instalment of [Amount] for [Batch name] is due on [Due date]. You can pay at the front desk or by UPI. Reply here if you need help.',
      'approved',
      412,
      { suggestedAudience: 'overdue-fees' },
    ),
    T(
      'tpl-test-reminder',
      'Test reminder, one day before',
      'Hello [Student name], your test [Test name] starts tomorrow at [Test time]. Keep your phone charged and open the app a few minutes early. All the best!',
      'approved',
      1840,
      { suggestedAudience: 'all-students' },
    ),
    T(
      'tpl-welcome',
      'Welcome and first-day details',
      'Welcome to Pariksha Academy, [Student name]! Your batch [Batch name] starts soon. Please carry your ID card on the first day. Reply here if you need help.',
      'approved',
      236,
    ),
    T(
      'tpl-result',
      'Result announcement',
      'Hello [Student name], the result of [Test name] is out. Open the app to see your score, your rank and the analysis of every question.',
      'approved',
      96,
      { suggestedAudience: 'all-students' },
    ),
    T(
      'tpl-demo-confirm',
      'Demo class confirmation',
      'Hello [Student name], your demo class for [Batch name] is booked. Our counsellor will confirm the time on a call. Please arrive ten minutes early.',
      'approved',
      131,
    ),
    T(
      'tpl-fee-quote',
      'Fee quote and instalments',
      'Hello [Student name], as we discussed, your fee for [Batch name] after the scholarship is [Amount]. You can pay in instalments. Reply here and we will help you complete the admission.',
      'approved',
      87,
    ),
    T(
      'tpl-demo-invite',
      'Demo class invitation',
      'Hello [Student name], we would like to invite you to a free demo class for [Batch name]. Reply here with a time that suits you.',
      'in-review',
      0,
      { submittedOn: daysFromToday(-3) },
    ),
    T(
      'tpl-scholarship',
      'Scholarship test offer',
      'Hello [Student name], win a scholarship of up to 100 percent in our test for [Batch name]. Reply YES to book your seat.',
      'rejected',
      0,
      { rejectionReason: 'The text promises a scholarship without saying who can apply or how it is decided. Add the conditions and try again.' },
    ),
  ];
}

let seedCache: StoredTemplate[] | undefined;

function effective(template: StoredTemplate): WhatsAppTemplate {
  const { submittedAtMs, ...rest } = template;
  const approvedNow = rest.status === 'in-review' && submittedAtMs !== undefined && Date.now() - submittedAtMs >= DEMO_APPROVAL_MS;
  const result: WhatsAppTemplate = { ...rest, status: approvedNow ? 'approved' : rest.status, usedCount: rest.usedCount + (crm().whatsapp.uses[rest.id] ?? 0) };
  if (approvedNow) delete result.submittedOn;
  return result;
}

function storedTemplates(): StoredTemplate[] {
  seedCache ??= seedTemplates();
  const { created, edited } = crm().whatsapp.templates;
  return [...created, ...seedCache].map((template) => {
    const changes = edited[template.id];
    return changes ? { ...template, ...changes } : template;
  });
}

export function listTemplates(): WhatsAppTemplate[] {
  return storedTemplates().map(effective);
}

export function findTemplate(id: Id): WhatsAppTemplate | undefined {
  return listTemplates().find((template) => template.id === id);
}

export function recordTemplateUse(id: Id): void {
  crm().whatsapp.uses[id] = (crm().whatsapp.uses[id] ?? 0) + 1;
}

// ------------------------------------------------------------------ Audiences

function audiences(): AudienceOption[] {
  const overdue = overdueStudents();
  const students = allStudents().filter((student) => student.phone !== '');
  const options: AudienceOption[] = [
    { key: 'overdue-fees', recipients: overdue.filter((plan) => plan.whatsappOptIn).length, skipped: overdue.filter((plan) => !plan.whatsappOptIn).length },
    { key: 'all-students', recipients: students.filter((student) => studentOptedIn(student.id)).length, skipped: students.filter((student) => !studentOptedIn(student.id)).length },
  ];
  const byBatch = new Map<Id, { name: string; ids: Id[] }>();
  for (const student of students) {
    if (!student.batchId || !student.batchName) continue;
    const entry = byBatch.get(student.batchId) ?? { name: student.batchName, ids: [] };
    entry.ids.push(student.id);
    byBatch.set(student.batchId, entry);
  }
  for (const [id, entry] of byBatch) {
    const agreed = entry.ids.filter((studentId) => studentOptedIn(studentId)).length;
    options.push({ key: `batch:${id}`, name: entry.name, recipients: agreed, skipped: entry.ids.length - agreed });
  }
  return options;
}

// ------------------------------------------------------------------ Campaigns

function seedCampaigns(): Campaign[] {
  return [
    {
      id: 'cmp-001',
      name: 'Overdue fee reminder',
      templateId: 'tpl-fee-reminder',
      templateName: 'Fee reminder',
      audienceKey: 'overdue-fees',
      recipients: 14,
      scheduledAt: istAt(-2, 10, 0),
      delivered: 14,
      read: 12,
      replied: 5,
      status: 'sent',
    },
    {
      id: 'cmp-002',
      name: 'Full Test 08 reminder',
      templateId: 'tpl-test-reminder',
      templateName: 'Test reminder, one day before',
      audienceKey: 'group:all',
      audienceName: 'All test series students',
      recipients: 5210,
      scheduledAt: istAt(2, 18, 0),
      status: 'scheduled',
    },
    {
      id: 'cmp-003',
      name: 'NEET Full Test 05 reminder',
      templateId: 'tpl-test-reminder',
      templateName: 'Test reminder, one day before',
      audienceKey: 'group:neet',
      audienceName: 'NEET students',
      recipients: 4380,
      scheduledAt: istAt(1, 18, 0),
      status: 'scheduled',
    },
    {
      id: 'cmp-004',
      name: 'November results',
      templateId: 'tpl-result',
      templateName: 'Result announcement',
      audienceKey: 'group:all',
      audienceName: 'All test series students',
      recipients: 3980,
      scheduledAt: istAt(-3, 19, 0),
      delivered: 3902,
      read: 3411,
      replied: 208,
      status: 'sent',
    },
  ];
}

function campaigns(): Campaign[] {
  return [...crm().whatsapp.campaigns, ...seedCampaigns()].sort((a, b) => b.scheduledAt.localeCompare(a.scheduledAt));
}

export function getOverview(): WhatsAppOverview {
  return { templates: listTemplates(), campaigns: campaigns(), audiences: audiences() };
}

function invalid(details: Record<string, string[]>): ApiError {
  return new ApiError(422, { code: 'VALIDATION_FAILED', message: 'Please check the highlighted fields.', details });
}

function checkTemplate(request: SaveTemplateRequest, ignoreId?: Id): void {
  const details: Record<string, string[]> = {};
  const name = request.name.trim();
  const body = request.body.trim();
  if (name.length < 3 || name.length > 60) details.name = ['Use 3 to 60 characters for the name.'];
  else if (listTemplates().some((template) => template.id !== ignoreId && template.name.toLowerCase() === name.toLowerCase())) {
    details.name = ['A template with this name already exists.'];
  }
  const unknown = unknownVariablesIn(body);
  if (body.length < 20) details.body = ['Write at least 20 characters.'];
  else if (body.length > 600) details.body = ['Keep the message under 600 characters.'];
  else if (unknown.length > 0) {
    details.body = [`WhatsApp would not accept [${unknown[0] ?? ''}]. You can use: ${templateVariables.map((variable) => `[${variable}]`).join(', ')}.`];
  }
  if (Object.keys(details).length > 0) throw invalid(details);
}

export function createTemplate(request: SaveTemplateRequest): WhatsAppTemplate {
  checkTemplate(request);
  const body = request.body.trim();
  const template: StoredTemplate = {
    id: `tpl-new-${String(crm().whatsapp.templates.created.length + 1).padStart(3, '0')}`,
    name: request.name.trim(),
    body,
    variables: variablesIn(body),
    status: 'in-review',
    usedCount: 0,
    submittedOn: todayIst(),
    submittedAtMs: Date.now(),
  };
  crm().whatsapp.templates.created.unshift(template);
  persistCrm();
  return effective(template);
}

export function updateTemplate(id: Id, request: SaveTemplateRequest): WhatsAppTemplate {
  const current = storedTemplates().find((template) => template.id === id);
  if (!current) throw new ApiError(404, { code: 'TEMPLATE_NOT_FOUND', message: 'This template is no longer available.' });
  if (effective(current).status === 'in-review') {
    throw new ApiError(409, { code: 'TEMPLATE_IN_REVIEW', message: 'WhatsApp is reviewing this template. You can edit it after the review.' });
  }
  checkTemplate(request, id);
  const body = request.body.trim();
  const edited: Partial<StoredTemplate> = {
    name: request.name.trim(),
    body,
    variables: variablesIn(body),
    status: 'in-review',
    submittedOn: todayIst(),
    submittedAtMs: Date.now(),
  };
  const created = crm().whatsapp.templates.created.find((template) => template.id === id);
  if (created) {
    Object.assign(created, edited);
    delete created.rejectionReason;
  } else {
    crm().whatsapp.templates.edited[id] = { ...crm().whatsapp.templates.edited[id], ...edited };
    // A seeded template that was rejected loses its reason once it is sent again.
    const saved = crm().whatsapp.templates.edited[id];
    if (saved) saved.rejectionReason = undefined;
  }
  persistCrm();
  const result = findTemplate(id);
  if (!result) throw new ApiError(404, { code: 'TEMPLATE_NOT_FOUND', message: 'This template is no longer available.' });
  return result;
}

export function createCampaign(request: CreateCampaignRequest, user: User): Campaign {
  const details: Record<string, string[]> = {};
  const name = request.name.trim();
  const template = findTemplate(request.templateId);
  const audience = audiences().find((option) => option.key === request.audience);
  if (name.length < 3 || name.length > 80) details.name = ['Use 3 to 80 characters for the name.'];
  if (!template) details.templateId = ['Choose a template.'];
  else if (template.status !== 'approved') details.templateId = ['WhatsApp has not approved this template yet. Choose an approved one.'];
  if (!audience) details.audience = ['Choose who the message goes to.'];
  else if (audience.recipients === 0) details.audience = ['Nobody in this group has agreed to WhatsApp messages.'];
  let scheduledAt = new Date().toISOString();
  if (request.when === 'later') {
    const when = request.scheduledAt ? new Date(request.scheduledAt) : null;
    if (!when || Number.isNaN(when.getTime())) details.scheduledAt = ['Choose a date and time.'];
    else if (when.getTime() < Date.now() + 5 * 60_000) details.scheduledAt = ['Choose a time at least 5 minutes from now.'];
    else scheduledAt = when.toISOString();
  }
  if (Object.keys(details).length > 0 || !template || !audience) throw invalid(details);

  const campaign: Campaign = {
    id: `cmp-new-${String(crm().whatsapp.campaigns.length + 1).padStart(3, '0')}`,
    name,
    templateId: template.id,
    templateName: template.name,
    audienceKey: audience.key,
    recipients: audience.recipients,
    scheduledAt,
    status: request.when === 'now' ? 'sent' : request.when === 'later' ? 'scheduled' : 'draft',
  };
  if (audience.name) campaign.audienceName = audience.name;
  if (campaign.status === 'sent') {
    campaign.delivered = Math.round(audience.recipients * 0.97);
    campaign.read = Math.round(campaign.delivered * 0.86);
    campaign.replied = Math.round(campaign.read * 0.06);
    crm().whatsapp.uses[template.id] = (crm().whatsapp.uses[template.id] ?? 0) + audience.recipients;
  }
  void user;
  crm().whatsapp.campaigns.unshift(campaign);
  persistCrm();
  return campaign;
}

/** One reminder to one student, from the fee screen. */
export function sendFeeReminder(studentId: Id): ReminderResult {
  const plan = getFeePlan(studentId);
  if (!plan.whatsappOptIn) {
    throw new ApiError(409, { code: 'NO_CONSENT', message: 'This family has not agreed to WhatsApp messages. Call them instead.' });
  }
  if (!plan.next) throw new ApiError(409, { code: 'NOTHING_DUE', message: 'This student has paid in full. There is nothing to remind.' });
  const template = findTemplate('tpl-fee-reminder');
  if (!template || template.status !== 'approved') {
    throw new ApiError(409, { code: 'TEMPLATE_NOT_APPROVED', message: 'The fee reminder template is not approved right now.' });
  }
  const message = fillTemplate(template.body, {
    'Student name': plan.studentName,
    Amount: formatINR(plan.next.amount),
    'Batch name': plan.batchName,
    'Due date': formatDate(plan.next.dueOn),
  });
  recordTemplateUse(template.id);
  persistCrm();
  return { studentName: plan.studentName, message };
}
