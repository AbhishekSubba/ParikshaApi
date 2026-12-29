import { examFamilies } from '@/config/exams';
import type { Difficulty, ExamFamily, QuestionQuery, QuestionStatus, QuestionType } from '@/types';

export const questionTypes: readonly QuestionType[] = ['single', 'multiple', 'numerical', 'passage'];
export const difficulties: readonly Difficulty[] = ['easy', 'medium', 'hard'];
export const questionStatuses: readonly QuestionStatus[] = ['published', 'draft', 'in-review', 'archived'];

export const BANK_PAGE_SIZE = 10;

/** What the bank screen shows, as it is kept in the address so a filtered list can be shared or reloaded. */
export interface BankFilters {
  exam: ExamFamily | '';
  subject: string;
  topic: string;
  type: QuestionType | '';
  difficulty: Difficulty | '';
  /** "published" unless the person chose otherwise. */
  status: QuestionStatus | 'all';
  search: string;
  /** 1 for the first page. */
  page: number;
}

function oneOf<T extends string>(value: string | null, allowed: readonly T[]): T | '' {
  return allowed.find((item) => item === value) ?? '';
}

export function filtersFromParams(params: URLSearchParams): BankFilters {
  const status = params.get('status');
  const page = Number(params.get('page'));
  return {
    exam: oneOf(params.get('exam'), examFamilies),
    subject: params.get('subject') ?? '',
    topic: params.get('topic') ?? '',
    type: oneOf(params.get('type'), questionTypes),
    difficulty: oneOf(params.get('difficulty'), difficulties),
    status: status === 'all' ? 'all' : (oneOf(status, questionStatuses) || 'published'),
    search: params.get('q') ?? '',
    page: Number.isInteger(page) && page > 0 ? page : 1,
  };
}

/** Only what differs from the defaults goes in the address. */
export function paramsFromFilters(filters: BankFilters): URLSearchParams {
  const params = new URLSearchParams();
  if (filters.exam) params.set('exam', filters.exam);
  if (filters.subject) params.set('subject', filters.subject);
  if (filters.topic) params.set('topic', filters.topic);
  if (filters.type) params.set('type', filters.type);
  if (filters.difficulty) params.set('difficulty', filters.difficulty);
  if (filters.status !== 'published') params.set('status', filters.status);
  if (filters.search.trim()) params.set('q', filters.search.trim());
  if (filters.page > 1) params.set('page', String(filters.page));
  return params;
}

export function queryFromFilters(filters: BankFilters): QuestionQuery {
  return {
    page: filters.page,
    pageSize: BANK_PAGE_SIZE,
    ...(filters.exam ? { exam: filters.exam } : {}),
    ...(filters.subject ? { subject: filters.subject } : {}),
    ...(filters.topic ? { topic: filters.topic } : {}),
    ...(filters.type ? { type: filters.type } : {}),
    ...(filters.difficulty ? { difficulty: filters.difficulty } : {}),
    ...(filters.status !== 'all' ? { status: filters.status } : {}),
    ...(filters.search.trim() ? { search: filters.search.trim() } : {}),
  };
}

/** True when something other than the default view is chosen. */
export function hasActiveFilters(filters: BankFilters): boolean {
  return Boolean(filters.exam || filters.subject || filters.topic || filters.type || filters.difficulty || filters.search.trim() || filters.status !== 'published');
}
