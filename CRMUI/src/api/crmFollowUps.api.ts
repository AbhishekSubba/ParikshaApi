import { env } from '@/config/env';
import { completeFollowUp as saveDone, getFollowUps as listFromStore, scheduleFollowUp as saveFollowUp } from '@/mocks/crm/followUps';
import type { FollowUp, FollowUpBoard, FollowUpQuery, Id, ScheduleFollowUpRequest } from '@/types';
import { requirePermission } from './crmGuard';
import { http } from './http';
import { simulate } from './mock';
import { withQuery } from './query';

/**
 * The follow-ups of one week, the ones that need attention now, and the counts for the cards.
 *
 * .NET: GET /api/v1/crm/follow-ups?weekStart=2026-11-30&counsellorId=
 *   200: FollowUpBoard
 */
export async function getFollowUps(query: FollowUpQuery): Promise<FollowUpBoard> {
  if (!env.useMockApi) return http.get<FollowUpBoard>(withQuery('/crm/follow-ups', query));
  return simulate(() => {
    requirePermission('view-leads');
    return listFromStore(query);
  });
}

/**
 * Books a follow-up for a lead.
 *
 * .NET: POST /api/v1/crm/leads/{leadId}/follow-ups
 *   body:    ScheduleFollowUpRequest
 *   201:     FollowUp
 *   409:     { code: "LEAD_CLOSED" }
 *   422:     { code: "VALIDATION_FAILED", details: { dueAt: ["Choose a time that has not passed."] } }
 */
export async function scheduleFollowUp(leadId: Id, request: ScheduleFollowUpRequest): Promise<FollowUp> {
  if (!env.useMockApi) return http.post<FollowUp>(`/crm/leads/${encodeURIComponent(leadId)}/follow-ups`, request);
  return simulate(
    () => saveFollowUp(leadId, request, requirePermission('edit-leads')),
    { minMs: 300, maxMs: 600 },
  );
}

/**
 * Marks a follow-up as done.
 *
 * .NET: POST /api/v1/crm/follow-ups/{id}/done
 *   200: FollowUp
 *   404: { code: "FOLLOW_UP_NOT_FOUND" }
 */
export async function completeFollowUp(id: Id): Promise<FollowUp> {
  if (!env.useMockApi) return http.post<FollowUp>(`/crm/follow-ups/${encodeURIComponent(id)}/done`);
  return simulate(
    () => saveDone(id, requirePermission('edit-leads')),
    { minMs: 250, maxMs: 500 },
  );
}
