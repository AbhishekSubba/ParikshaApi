/** Identifier. Always a string, as the .NET API sends ids as strings. */
export type Id = string;

/** ISO 8601 date-time string, for example "2026-12-06T03:30:00Z". */
export type IsoDateTime = string;

/** ISO 8601 calendar date, for example "2026-12-06". */
export type IsoDate = string;

/** Rich text stored as sanitised HTML. Maths is stored as <span data-latex="..."> and rendered with KaTeX. */
export interface RichText {
  html: string;
}

export interface Paged<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

export interface PageQuery {
  page?: number;
  pageSize?: number;
  search?: string;
  sort?: string;
  order?: 'asc' | 'desc';
}

/** Error body returned by the .NET API (RFC 7807 style, trimmed). */
export interface ApiErrorBody {
  code: string;
  message: string;
  /** Field name to list of messages, for validation errors. */
  details?: Record<string, string[]>;
}
