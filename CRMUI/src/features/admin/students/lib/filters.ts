import type { SortState } from '@/components/common/DataTable';
import type { StudentQuery, StudentStatus } from '@/types';

export const studentStatuses: readonly StudentStatus[] = ['active', 'invited', 'inactive'];
export const STUDENTS_PAGE_SIZE = 10;

/** The columns the server can sort by. */
export const studentSortColumns = ['name', 'testsTaken', 'avgPercentile', 'lastActiveAt'] as const;
export type StudentSortColumn = (typeof studentSortColumns)[number];

export interface StudentFilters {
  batchId: string;
  seriesId: string;
  city: string;
  status: StudentStatus | '';
  search: string;
  sort: SortState | null;
  page: number;
}

export function studentFiltersFromParams(params: URLSearchParams): StudentFilters {
  const status = params.get('status');
  const page = Number(params.get('page'));
  const sortColumn = studentSortColumns.find((column) => column === params.get('sort'));
  return {
    batchId: params.get('batch') ?? '',
    seriesId: params.get('series') ?? '',
    city: params.get('city') ?? '',
    status: studentStatuses.find((item) => item === status) ?? '',
    search: params.get('q') ?? '',
    sort: sortColumn ? { columnId: sortColumn, direction: params.get('order') === 'desc' ? 'desc' : 'asc' } : null,
    page: Number.isInteger(page) && page > 0 ? page : 1,
  };
}

export function paramsFromStudentFilters(filters: StudentFilters): URLSearchParams {
  const params = new URLSearchParams();
  if (filters.batchId) params.set('batch', filters.batchId);
  if (filters.seriesId) params.set('series', filters.seriesId);
  if (filters.city) params.set('city', filters.city);
  if (filters.status) params.set('status', filters.status);
  if (filters.search.trim()) params.set('q', filters.search.trim());
  if (filters.sort) {
    params.set('sort', filters.sort.columnId);
    params.set('order', filters.sort.direction);
  }
  if (filters.page > 1) params.set('page', String(filters.page));
  return params;
}

/** The filters without the page, for the export: it takes everyone who matches. */
export function filterQueryOf(filters: StudentFilters): StudentQuery {
  return {
    ...(filters.batchId ? { batchId: filters.batchId } : {}),
    ...(filters.seriesId ? { seriesId: filters.seriesId } : {}),
    ...(filters.city ? { city: filters.city } : {}),
    ...(filters.status ? { status: filters.status } : {}),
    ...(filters.search.trim() ? { search: filters.search.trim() } : {}),
    ...(filters.sort ? { sort: filters.sort.columnId, order: filters.sort.direction } : {}),
  };
}

export function queryFromStudentFilters(filters: StudentFilters): StudentQuery {
  return { ...filterQueryOf(filters), page: filters.page, pageSize: STUDENTS_PAGE_SIZE };
}

export function hasStudentFilters(filters: StudentFilters): boolean {
  return Boolean(filters.batchId || filters.seriesId || filters.city || filters.status || filters.search.trim());
}
