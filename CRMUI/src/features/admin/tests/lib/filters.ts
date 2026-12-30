import type { TestListQuery, TestListStatus } from '@/types';

export const testStatuses: readonly TestListStatus[] = ['draft', 'to-check', 'approved', 'scheduled', 'live', 'ended'];
export const TESTS_PAGE_SIZE = 10;

export interface TestFilters {
  status: TestListStatus | 'all';
  seriesId: string;
  search: string;
  page: number;
}

export function testFiltersFromParams(params: URLSearchParams): TestFilters {
  const status = params.get('status');
  const page = Number(params.get('page'));
  return {
    status: testStatuses.find((item) => item === status) ?? 'all',
    seriesId: params.get('series') ?? '',
    search: params.get('q') ?? '',
    page: Number.isInteger(page) && page > 0 ? page : 1,
  };
}

export function paramsFromTestFilters(filters: TestFilters): URLSearchParams {
  const params = new URLSearchParams();
  if (filters.status !== 'all') params.set('status', filters.status);
  if (filters.seriesId) params.set('series', filters.seriesId);
  if (filters.search.trim()) params.set('q', filters.search.trim());
  if (filters.page > 1) params.set('page', String(filters.page));
  return params;
}

export function queryFromTestFilters(filters: TestFilters): TestListQuery {
  return {
    page: filters.page,
    pageSize: TESTS_PAGE_SIZE,
    ...(filters.status !== 'all' ? { status: filters.status } : {}),
    ...(filters.seriesId ? { seriesId: filters.seriesId } : {}),
    ...(filters.search.trim() ? { search: filters.search.trim() } : {}),
  };
}
