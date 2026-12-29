import { feeStatuses } from '@/config/crm';
import type { FeeQuery, FeeStatus } from '@/types';

/** What the Fees screen keeps in the address. */
export interface FeeFilters {
  search: string;
  batchId: string;
  status: FeeStatus | '';
  page: number;
  /** The student whose instalments are open on the right. */
  student: string;
}

export const FEE_PAGE_SIZE = 10;

export function feeFiltersFromParams(params: URLSearchParams): FeeFilters {
  const status = params.get('status');
  const page = Number.parseInt(params.get('page') ?? '1', 10);
  return {
    search: params.get('q') ?? '',
    batchId: params.get('batch') ?? '',
    status: feeStatuses.find((item) => item === status) ?? '',
    page: Number.isFinite(page) && page > 0 ? page : 1,
    student: params.get('student') ?? '',
  };
}

export function paramsFromFeeFilters(filters: FeeFilters): URLSearchParams {
  const params = new URLSearchParams();
  if (filters.search.trim()) params.set('q', filters.search.trim());
  if (filters.batchId) params.set('batch', filters.batchId);
  if (filters.status) params.set('status', filters.status);
  if (filters.page > 1) params.set('page', String(filters.page));
  if (filters.student) params.set('student', filters.student);
  return params;
}

export function queryFromFeeFilters(filters: FeeFilters): FeeQuery {
  return {
    page: filters.page,
    pageSize: FEE_PAGE_SIZE,
    ...(filters.search.trim() ? { search: filters.search.trim() } : {}),
    ...(filters.batchId ? { batchId: filters.batchId } : {}),
    ...(filters.status ? { status: filters.status } : {}),
  };
}

export function hasFeeFilters(filters: FeeFilters): boolean {
  return Boolean(filters.search.trim() || filters.batchId || filters.status);
}
