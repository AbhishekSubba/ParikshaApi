import { useMemo, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { ArrowDown, ArrowUp, ArrowUpDown, ChevronLeft, ChevronRight } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Skeleton } from '@/components/ui/skeleton';
import { DEFAULT_PAGE_SIZE } from '@/config/constants';
import { cn } from '@/lib/cn';
import { EmptyState } from './EmptyState';
import { ErrorState } from './ErrorState';

export interface DataColumn<T> {
  id: string;
  header: string;
  cell: (row: T) => ReactNode;
  /** Give a value to make the column sortable when the table sorts the rows it holds. */
  sortValue?: (row: T) => string | number;
  /** In server mode the server sorts, so the column only says that it can be sorted. */
  sortable?: boolean;
  align?: 'left' | 'right' | 'center';
  className?: string;
  /** Hide the header text visually but keep it for screen readers. Use for the actions column. */
  hideHeader?: boolean;
}

export interface SortState {
  columnId: string;
  direction: 'asc' | 'desc';
}

/**
 * Server mode: the rows are one page that the server has already cut and sorted.
 * The table shows the page it is given and asks the parent for a different one.
 */
export interface ServerPaging {
  /** 1 for the first page. */
  page: number;
  pageSize: number;
  total: number;
  onPageChange: (page: number) => void;
  sort?: SortState | null;
  onSortChange?: (sort: SortState | null) => void;
  /** True while the next page is loading and the old one is still shown. */
  isFetching?: boolean;
}

export interface DataTableProps<T> {
  /** Read out by screen readers, for example "Questions in the question bank". */
  caption: string;
  columns: DataColumn<T>[];
  rows: T[] | undefined;
  getRowId: (row: T) => string;
  isLoading?: boolean;
  error?: unknown;
  onRetry?: () => void;
  emptyTitle?: string;
  emptyDescription?: string;
  emptyAction?: ReactNode;
  selectable?: boolean;
  selectedIds?: ReadonlySet<string>;
  onSelectedIdsChange?: (ids: Set<string>) => void;
  pageSize?: number;
  /** Set to false for short lists such as a top five. The page buttons and the "Showing" line are hidden. */
  pagination?: boolean;
  /** Below this width the table scrolls sideways instead of squashing. */
  minWidth?: number;
  rowClassName?: (row: T) => string | undefined;
  /** Leave out to let the table sort and page the rows it was given. */
  server?: ServerPaging;
}

const alignClass = { left: 'text-left', right: 'text-right', center: 'text-center' } as const;

function compare(a: string | number, b: string | number): number {
  if (typeof a === 'number' && typeof b === 'number') return a - b;
  return String(a).localeCompare(String(b), 'en-IN', { numeric: true, sensitivity: 'base' });
}

export function DataTable<T>({
  caption,
  columns,
  rows,
  getRowId,
  isLoading = false,
  error,
  onRetry,
  emptyTitle,
  emptyDescription,
  emptyAction,
  selectable = false,
  selectedIds,
  onSelectedIdsChange,
  pageSize = DEFAULT_PAGE_SIZE,
  pagination = true,
  minWidth = 720,
  rowClassName,
  server,
}: DataTableProps<T>) {
  const { t } = useTranslation();
  const [localSort, setLocalSort] = useState<SortState | null>(null);
  const [localPage, setLocalPage] = useState(0);
  const sort = server ? (server.sort ?? null) : localSort;

  const sortedRows = useMemo<T[]>(() => {
    const list = rows ?? [];
    if (server || !sort) return list;
    const column = columns.find((c) => c.id === sort.columnId);
    const getValue = column?.sortValue;
    if (!getValue) return list;
    const factor = sort.direction === 'asc' ? 1 : -1;
    return [...list].sort((a, b) => factor * compare(getValue(a), getValue(b)));
  }, [rows, columns, sort, server]);

  const effectivePageSize = server ? server.pageSize : pageSize;
  const totalRows = server ? server.total : sortedRows.length;
  const pageCount = Math.max(1, Math.ceil(totalRows / effectivePageSize));
  const safePage = server ? Math.min(Math.max(server.page, 1), pageCount) - 1 : Math.min(localPage, pageCount - 1);
  const start = safePage * effectivePageSize;
  const visibleRows = server ? sortedRows : sortedRows.slice(start, start + effectivePageSize);

  function goToPage(index: number): void {
    if (server) server.onPageChange(index + 1);
    else setLocalPage(index);
  }

  const selected = selectedIds ?? new Set<string>();
  const visibleIds = visibleRows.map(getRowId);
  const allVisibleSelected = visibleIds.length > 0 && visibleIds.every((id) => selected.has(id));

  function toggleSort(columnId: string): void {
    const next: SortState | null = !sort || sort.columnId !== columnId ? { columnId, direction: 'asc' } : sort.direction === 'asc' ? { columnId, direction: 'desc' } : null;
    if (server) {
      server.onSortChange?.(next);
    } else {
      setLocalPage(0);
      setLocalSort(next);
    }
  }

  function toggleRow(id: string): void {
    const next = new Set(selected);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    onSelectedIdsChange?.(next);
  }

  function toggleAllVisible(): void {
    const next = new Set(selected);
    if (allVisibleSelected) visibleIds.forEach((id) => next.delete(id));
    else visibleIds.forEach((id) => next.add(id));
    onSelectedIdsChange?.(next);
  }

  if (error) {
    return <ErrorState error={error} onRetry={onRetry} />;
  }

  const showEmpty = !isLoading && totalRows === 0;
  const canSort = (column: DataColumn<T>): boolean => (server ? Boolean(column.sortable) : Boolean(column.sortValue));

  return (
    <div className="overflow-hidden rounded-2xl border bg-card" aria-busy={server?.isFetching || undefined}>
      <div className={cn('relative overflow-x-auto transition-opacity', server?.isFetching && 'opacity-60')}>
        <table className="w-full border-collapse text-sm" style={{ minWidth }}>
          <caption className="sr-only">{caption}</caption>
          <thead>
            <tr className="bg-muted text-xs font-semibold text-muted-foreground">
              {selectable ? (
                <th scope="col" className="w-11 px-3 py-2.5 text-left">
                  <Checkbox
                    aria-label={`Select all rows on this page. ${caption}`}
                    checked={allVisibleSelected}
                    onChange={toggleAllVisible}
                    disabled={isLoading || visibleIds.length === 0}
                  />
                </th>
              ) : null}
              {columns.map((column) => {
                const direction = sort !== null && sort.columnId === column.id ? sort.direction : null;
                const ariaSort = direction === 'asc' ? 'ascending' : direction === 'desc' ? 'descending' : canSort(column) ? 'none' : undefined;
                return (
                  <th key={column.id} scope="col" aria-sort={ariaSort} className={cn('px-3 py-2.5 font-semibold', alignClass[column.align ?? 'left'])}>
                    {column.hideHeader ? (
                      <span className="sr-only">{column.header}</span>
                    ) : canSort(column) ? (
                      <button
                        type="button"
                        onClick={() => toggleSort(column.id)}
                        className="inline-flex min-h-8 items-center gap-1 rounded-md font-semibold hover:text-foreground"
                      >
                        {column.header}
                        {direction === 'asc' ? (
                          <ArrowUp className="size-3.5" aria-hidden="true" />
                        ) : direction === 'desc' ? (
                          <ArrowDown className="size-3.5" aria-hidden="true" />
                        ) : (
                          <ArrowUpDown className="size-3.5 opacity-60" aria-hidden="true" />
                        )}
                      </button>
                    ) : (
                      column.header
                    )}
                  </th>
                );
              })}
            </tr>
          </thead>
          <tbody>
            {isLoading
              ? Array.from({ length: Math.min(effectivePageSize, 5) }, (_, rowIndex) => (
                  <tr key={`skeleton-${rowIndex}`} className="border-t">
                    {selectable ? (
                      <td className="px-3 py-3">
                        <Skeleton className="size-5" />
                      </td>
                    ) : null}
                    {columns.map((column) => (
                      <td key={column.id} className="px-3 py-3">
                        <Skeleton className="h-4 w-full max-w-40" />
                      </td>
                    ))}
                  </tr>
                ))
              : visibleRows.map((row) => {
                  const id = getRowId(row);
                  const isSelected = selected.has(id);
                  return (
                    <tr key={id} className={cn('border-t align-middle', isSelected && 'bg-primary-soft', rowClassName?.(row))}>
                      {selectable ? (
                        <td className="px-3 py-3">
                          <Checkbox aria-label={`Select row ${id}`} checked={isSelected} onChange={() => toggleRow(id)} />
                        </td>
                      ) : null}
                      {columns.map((column) => (
                        <td key={column.id} className={cn('px-3 py-3', alignClass[column.align ?? 'left'], column.className)}>
                          {column.cell(row)}
                        </td>
                      ))}
                    </tr>
                  );
                })}
          </tbody>
        </table>
      </div>

      {isLoading ? (
        <p className="sr-only" role="status">
          {t('common.loading')}
        </p>
      ) : null}

      {showEmpty ? <EmptyState title={emptyTitle ?? t('common.emptyTitle')} description={emptyDescription} action={emptyAction} /> : null}

      {pagination && !isLoading && totalRows > 0 ? (
        <div className="flex flex-wrap items-center justify-between gap-3 border-t px-4 py-2.5">
          <p className="text-sm text-muted-foreground" aria-live="polite">
            {t('common.showing', { from: start + 1, to: Math.min(start + effectivePageSize, totalRows), total: totalRows })}
          </p>
          <div className="flex items-center gap-2">
            <Button variant="secondary" size="sm" onClick={() => goToPage(safePage - 1)} disabled={safePage === 0}>
              <ChevronLeft aria-hidden="true" />
              {t('common.previous')}
            </Button>
            <Button variant="secondary" size="sm" onClick={() => goToPage(safePage + 1)} disabled={safePage >= pageCount - 1}>
              {t('common.next')}
              <ChevronRight aria-hidden="true" />
            </Button>
          </div>
        </div>
      ) : null}
    </div>
  );
}
