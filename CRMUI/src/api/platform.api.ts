import { env } from '@/config/env';
import { deleteItem as deleteInStore, listAudit as auditFromStore, listItems as itemsFromStore, overviewNow, restoreItem as restoreInStore } from '@/mocks/platform';
import type { AuditEntry, AuditQuery, Id, Paged, PlatformItem, PlatformItemsQuery, PlatformKind, PlatformOverview } from '@/types';
import { requireAdmin, requireSuperAdmin } from './adminGuard';
import { http } from './http';
import { simulate } from './mock';
import { withQuery } from './query';

/**
 * The numbers of the whole platform.
 *
 * .NET: GET /api/v1/platform/overview      (super admin)
 *   200: PlatformOverview
 */
export async function getPlatformOverview(): Promise<PlatformOverview> {
  if (!env.useMockApi) return http.get<PlatformOverview>('/platform/overview');
  return simulate(() => {
    requireSuperAdmin();
    return overviewNow();
  });
}

/**
 * One page of people, tests, series, questions, batches, leads or coupons.
 *
 * .NET: GET /api/v1/platform/items/{kind}?search=&deleted=&page=&pageSize=      (super admin)
 *   200: Paged<PlatformItem>
 */
export async function listPlatformItems(kind: PlatformKind, query: PlatformItemsQuery): Promise<Paged<PlatformItem>> {
  if (!env.useMockApi) return http.get<Paged<PlatformItem>>(withQuery(`/platform/items/${kind}`, { ...query, deleted: query.deleted ? 'true' : undefined }));
  return simulate(() => {
    requireSuperAdmin();
    return itemsFromStore(kind, query);
  });
}

/**
 * Deletes something. Nothing is erased, so it can be brought back.
 *
 * .NET: DELETE /api/v1/platform/items/{kind}/{id}      (super admin)
 *   204
 *   404: { code: "ITEM_NOT_FOUND" }
 *   409: { code: "ITEM_PROTECTED" }   a super admin
 */
export async function deletePlatformItem(kind: PlatformKind, id: Id): Promise<void> {
  if (!env.useMockApi) return http.delete<void>(`/platform/items/${kind}/${encodeURIComponent(id)}`);
  return simulate(() => {
    requireSuperAdmin();
    deleteInStore(kind, id);
  });
}

/**
 * Brings back something that was deleted.
 *
 * .NET: POST /api/v1/platform/items/{kind}/{id}/restore      (super admin)
 *   204
 *   404: { code: "ITEM_NOT_FOUND" }
 *   409: { code: "RESTORE_CONFLICT" }   something in use has the same email, name, phone or code
 */
export async function restorePlatformItem(kind: PlatformKind, id: Id): Promise<void> {
  if (!env.useMockApi) return http.post<void>(`/platform/items/${kind}/${encodeURIComponent(id)}/restore`);
  return simulate(() => {
    requireSuperAdmin();
    restoreInStore(kind, id);
  });
}

/**
 * Who changed what, newest first.
 *
 * .NET: GET /api/v1/admin/audit?action=&page=&pageSize=      (admin and super admin)
 *   200: Paged<AuditEntry>
 */
export async function listAudit(query: AuditQuery): Promise<Paged<AuditEntry>> {
  if (!env.useMockApi) return http.get<Paged<AuditEntry>>(withQuery('/admin/audit', query));
  return simulate(() => {
    requireAdmin();
    return auditFromStore(query);
  });
}
