import { env } from '@/config/env';
import {
  addEvent as saveEvent,
  createLead as saveLead,
  getLead as findLead,
  listEvents as listFromStore,
  listLeads as listFromLeads,
  moveLead as saveMove,
  revealPhone as findPhone,
  sendWhatsApp as saveWhatsApp,
  updateQuote as saveQuote,
} from '@/mocks/crm/leads';
import { listCounsellors as listFromStaff } from '@/mocks/crm/staff';
import type {
  AddLeadEventRequest,
  CreateLeadRequest,
  Id,
  LeadDetail,
  LeadEvent,
  LeadList,
  LeadQuery,
  LeadSummary,
  MoveLeadRequest,
  SendLeadWhatsAppRequest,
  UpdateQuoteRequest,
} from '@/types';
import { requirePermission } from './crmGuard';
import { http } from './http';
import { simulate } from './mock';
import { withQuery } from './query';

/**
 * Every lead that matches the filters, with the counts for the header and the board.
 * Phone numbers come back hidden. The board needs every lead at once, so this is not paged.
 *
 * .NET: GET /api/v1/crm/leads?search=&counsellorId=&exam=&source=&followUpDue=
 *   200: LeadList
 */
export async function listLeads(query: LeadQuery): Promise<LeadList> {
  if (!env.useMockApi) return http.get<LeadList>(withQuery('/crm/leads', query));
  return simulate(() => {
    requirePermission('view-leads');
    return listFromLeads(query);
  });
}

/**
 * One lead with its fee quote and its next follow-up.
 *
 * .NET: GET /api/v1/crm/leads/{id}
 *   200: LeadDetail
 *   404: { code: "LEAD_NOT_FOUND" }
 */
export async function getLead(id: Id): Promise<LeadDetail> {
  if (!env.useMockApi) return http.get<LeadDetail>(`/crm/leads/${encodeURIComponent(id)}`);
  return simulate(() => {
    requirePermission('view-leads');
    return findLead(id);
  });
}

/**
 * The full phone number of a lead. The server records who asked, because a phone number is personal data.
 *
 * .NET: POST /api/v1/crm/leads/{id}/reveal-phone
 *   200: { phone: string }
 *   404: { code: "LEAD_NOT_FOUND" }
 */
export async function revealLeadPhone(id: Id): Promise<string> {
  if (!env.useMockApi) return (await http.post<{ phone: string }>(`/crm/leads/${encodeURIComponent(id)}/reveal-phone`)).phone;
  return simulate(() => {
    requirePermission('view-leads');
    return findPhone(id);
  });
}

/**
 * The timeline of a lead, newest first.
 *
 * .NET: GET /api/v1/crm/leads/{id}/events
 *   200: LeadEvent[]
 */
export async function listLeadEvents(id: Id): Promise<LeadEvent[]> {
  if (!env.useMockApi) return http.get<LeadEvent[]>(`/crm/leads/${encodeURIComponent(id)}/events`);
  return simulate(() => {
    requirePermission('view-leads');
    return listFromStore(id);
  });
}

/**
 * Adds a lead. A follow-up is booked at the same time when a time is given.
 *
 * .NET: POST /api/v1/crm/leads
 *   body:    CreateLeadRequest
 *   201:     LeadDetail
 *   422:     { code: "VALIDATION_FAILED", details: { phone: ["A lead with this number already exists: Rohan Mehta."] } }
 */
export async function createLead(request: CreateLeadRequest): Promise<LeadDetail> {
  if (!env.useMockApi) return http.post<LeadDetail>('/crm/leads', request);
  return simulate(
    () => saveLead(request, requirePermission('edit-leads')),
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Moves a lead to another stage. A lead is lost with a reason. An admitted lead cannot be moved again.
 *
 * .NET: PUT /api/v1/crm/leads/{id}/stage
 *   body:    MoveLeadRequest
 *   200:     LeadSummary
 *   404:     { code: "LEAD_NOT_FOUND" }
 *   409:     { code: "ALREADY_ADMITTED" }
 *   422:     { code: "VALIDATION_FAILED", details: { lostReason: [...] } }
 */
export async function moveLead(id: Id, request: MoveLeadRequest): Promise<LeadSummary> {
  if (!env.useMockApi) return http.put<LeadSummary>(`/crm/leads/${encodeURIComponent(id)}/stage`, request);
  return simulate(
    () => saveMove(id, request, requirePermission('edit-leads')),
    { minMs: 250, maxMs: 500 },
  );
}

/**
 * Changes the fee quote: the course fee, the scholarship and how the family will pay.
 *
 * .NET: PUT /api/v1/crm/leads/{id}/quote
 *   body:    UpdateQuoteRequest
 *   200:     LeadDetail
 *   422:     { code: "VALIDATION_FAILED", details: { scholarshipPercent: [...] } }
 */
export async function updateLeadQuote(id: Id, request: UpdateQuoteRequest): Promise<LeadDetail> {
  if (!env.useMockApi) return http.put<LeadDetail>(`/crm/leads/${encodeURIComponent(id)}/quote`, request);
  return simulate(
    () => saveQuote(id, request, requirePermission('edit-leads')),
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Writes a note or a call log on the timeline.
 *
 * .NET: POST /api/v1/crm/leads/{id}/events
 *   body:    AddLeadEventRequest
 *   201:     LeadEvent
 *   422:     { code: "VALIDATION_FAILED", details: { text: [...] } }
 */
export async function addLeadEvent(id: Id, request: AddLeadEventRequest): Promise<LeadEvent> {
  if (!env.useMockApi) return http.post<LeadEvent>(`/crm/leads/${encodeURIComponent(id)}/events`, request);
  return simulate(
    () => saveEvent(id, request, requirePermission('edit-leads')),
    { minMs: 300, maxMs: 600 },
  );
}

/**
 * Sends an approved WhatsApp template to the family and writes it on the timeline.
 *
 * .NET: POST /api/v1/crm/leads/{id}/whatsapp
 *   body:    SendLeadWhatsAppRequest
 *   201:     LeadEvent
 *   409:     { code: "NO_CONSENT" } | { code: "TEMPLATE_NOT_APPROVED" }
 */
export async function sendLeadWhatsApp(id: Id, request: SendLeadWhatsAppRequest): Promise<LeadEvent> {
  if (!env.useMockApi) return http.post<LeadEvent>(`/crm/leads/${encodeURIComponent(id)}/whatsapp`, request);
  return simulate(
    () => saveWhatsApp(id, request, requirePermission('edit-leads', 'send-whatsapp')),
    { minMs: 500, maxMs: 900 },
  );
}

/**
 * The staff who can look after leads.
 *
 * .NET: GET /api/v1/crm/counsellors
 *   200: { id: string, name: string }[]
 */
export async function listCounsellors(): Promise<{ id: Id; name: string }[]> {
  if (!env.useMockApi) return http.get<{ id: Id; name: string }[]>('/crm/counsellors');
  return simulate(() => listFromStaff(requirePermission('view-leads')));
}
