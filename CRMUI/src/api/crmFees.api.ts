import { env } from '@/config/env';
import { exportFeesCsv, getFeePlan as findPlan, listFees as listFromStore, recordPayment as savePayment } from '@/mocks/crm/fees';
import { sendFeeReminder as sendReminder } from '@/mocks/crm/whatsapp';
import type { FeePage, FeePlan, FeeQuery, Id, RecordPaymentRequest, ReminderResult } from '@/types';
import { requirePermission } from './crmGuard';
import { http } from './http';
import { simulate } from './mock';
import { withQuery } from './query';

/**
 * One page of students with their fee balances, and the totals for every student on a plan.
 *
 * .NET: GET /api/v1/crm/fees?batchId=&status=&search=&page=&pageSize=
 *   200: FeePage
 */
export async function listFees(query: FeeQuery): Promise<FeePage> {
  if (!env.useMockApi) return http.get<FeePage>(withQuery('/crm/fees', query));
  return simulate(() => {
    requirePermission('collect-fees', 'see-revenue');
    return listFromStore(query);
  });
}

/**
 * The instalments and receipts of one student.
 *
 * .NET: GET /api/v1/crm/fees/{studentId}
 *   200: FeePlan
 *   404: { code: "FEE_PLAN_NOT_FOUND" }
 */
export async function getFeePlan(studentId: Id): Promise<FeePlan> {
  if (!env.useMockApi) return http.get<FeePlan>(`/crm/fees/${encodeURIComponent(studentId)}`);
  return simulate(() => {
    requirePermission('collect-fees', 'see-revenue');
    return findPlan(studentId);
  });
}

/**
 * Writes down a payment and gives it a receipt number. Money goes to the oldest unpaid instalment first.
 *
 * .NET: POST /api/v1/crm/fees/{studentId}/payments
 *   body:    RecordPaymentRequest
 *   201:     FeePlan
 *   422:     { code: "VALIDATION_FAILED", details: { amount: ["This is more than the balance of ₹50,000."] } }
 */
export async function recordPayment(studentId: Id, request: RecordPaymentRequest): Promise<FeePlan> {
  if (!env.useMockApi) return http.post<FeePlan>(`/crm/fees/${encodeURIComponent(studentId)}/payments`, request);
  return simulate(
    () => savePayment(studentId, request, requirePermission('collect-fees')),
    { minMs: 500, maxMs: 900 },
  );
}

/**
 * Every student that matches the filters, as a CSV statement. Not only the page on screen.
 *
 * .NET: GET /api/v1/crm/fees/export?batchId=&status=&search=
 *   200: text/csv
 */
export async function exportFees(query: FeeQuery): Promise<string> {
  if (!env.useMockApi) return http.getText(withQuery('/crm/fees/export', { ...query, page: undefined, pageSize: undefined }));
  return simulate(
    () => {
      requirePermission('collect-fees', 'see-revenue');
      return exportFeesCsv(query);
    },
    { minMs: 500, maxMs: 900 },
  );
}

/**
 * Sends the approved fee reminder to one family on WhatsApp.
 *
 * .NET: POST /api/v1/crm/fees/{studentId}/reminder
 *   200: ReminderResult
 *   409: { code: "NO_CONSENT" } | { code: "NOTHING_DUE" } | { code: "TEMPLATE_NOT_APPROVED" }
 */
export async function sendFeeReminder(studentId: Id): Promise<ReminderResult> {
  if (!env.useMockApi) return http.post<ReminderResult>(`/crm/fees/${encodeURIComponent(studentId)}/reminder`);
  return simulate(
    () => {
      requirePermission('collect-fees');
      return sendReminder(studentId);
    },
    { minMs: 500, maxMs: 900 },
  );
}
