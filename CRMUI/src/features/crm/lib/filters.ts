import { isExamFamily } from '@/config/exams';
import { leadSources } from '@/config/crm';
import type { ExamFamily, LeadQuery, LeadSource } from '@/types';

export type LeadView = 'board' | 'table';

/** What the Leads screen keeps in the address, so a filtered board can be shared or reloaded. */
export interface LeadFilters {
  view: LeadView;
  search: string;
  counsellorId: string;
  exam: ExamFamily | '';
  source: LeadSource | '';
  followUpDue: boolean;
}

export function leadFiltersFromParams(params: URLSearchParams): LeadFilters {
  const exam = params.get('exam');
  const source = params.get('source');
  return {
    view: params.get('view') === 'table' ? 'table' : 'board',
    search: params.get('q') ?? '',
    counsellorId: params.get('counsellor') ?? '',
    exam: isExamFamily(exam) ? exam : '',
    source: leadSources.find((item) => item === source) ?? '',
    followUpDue: params.get('due') === '1',
  };
}

export function paramsFromLeadFilters(filters: LeadFilters): URLSearchParams {
  const params = new URLSearchParams();
  if (filters.view === 'table') params.set('view', 'table');
  if (filters.search.trim()) params.set('q', filters.search.trim());
  if (filters.counsellorId) params.set('counsellor', filters.counsellorId);
  if (filters.exam) params.set('exam', filters.exam);
  if (filters.source) params.set('source', filters.source);
  if (filters.followUpDue) params.set('due', '1');
  return params;
}

export function queryFromLeadFilters(filters: LeadFilters): LeadQuery {
  return {
    ...(filters.search.trim() ? { search: filters.search.trim() } : {}),
    ...(filters.counsellorId ? { counsellorId: filters.counsellorId } : {}),
    ...(filters.exam ? { exam: filters.exam } : {}),
    ...(filters.source ? { source: filters.source } : {}),
    ...(filters.followUpDue ? { followUpDue: true } : {}),
  };
}

export function hasLeadFilters(filters: LeadFilters): boolean {
  return Boolean(filters.search.trim() || filters.counsellorId || filters.exam || filters.source || filters.followUpDue);
}
