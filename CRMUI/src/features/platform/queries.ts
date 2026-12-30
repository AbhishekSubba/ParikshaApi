import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { deletePlatformItem, getPlatformOverview, listAudit, listPlatformItems, restorePlatformItem } from '@/api/platform.api';
import type { AuditQuery, Id, PlatformItemsQuery, PlatformKind } from '@/types';

const platformKeys = {
  overview: ['platform', 'overview'] as const,
  items: (kind: PlatformKind, query: PlatformItemsQuery) => ['platform', 'items', kind, query] as const,
  audit: (query: AuditQuery) => ['platform', 'audit', query] as const,
};

export function usePlatformOverview() {
  return useQuery({ queryKey: platformKeys.overview, queryFn: getPlatformOverview });
}

export function usePlatformItems(kind: PlatformKind, query: PlatformItemsQuery) {
  return useQuery({ queryKey: platformKeys.items(kind, query), queryFn: () => listPlatformItems(kind, query), placeholderData: keepPreviousData });
}

/** Deleting or restoring can change any screen, for example a series with its tests, so everything is read again. */
export function useChangeItem(action: 'delete' | 'restore') {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ kind, id }: { kind: PlatformKind; id: Id }) => (action === 'delete' ? deletePlatformItem(kind, id) : restorePlatformItem(kind, id)),
    onSettled: () => queryClient.invalidateQueries(),
  });
}

export function useAudit(query: AuditQuery) {
  return useQuery({ queryKey: platformKeys.audit(query), queryFn: () => listAudit(query), placeholderData: keepPreviousData });
}
