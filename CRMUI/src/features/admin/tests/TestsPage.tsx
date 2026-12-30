import { useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { AlertTriangle, Plus, Search } from 'lucide-react';
import { paths } from '@/app/paths';
import { DataTable, type DataColumn } from '@/components/common/DataTable';
import { FilterChips } from '@/components/common/FilterChips';
import { PageHeader } from '@/components/common/PageHeader';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { useDebouncedValue } from '@/hooks/useDebouncedValue';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { formatDateTime, formatNumber } from '@/lib/format';
import type { AdminTestRow } from '@/types';
import { TestStatusBadge } from '../components/StatusBadge';
import { useSeriesOptions, useTestPage } from '../queries';
import { paramsFromTestFilters, queryFromTestFilters, testFiltersFromParams, type TestFilters } from './lib/filters';

type StatusChoice = TestFilters['status'];

export function TestsPage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.testsAdmin'));

  const [params, setParams] = useSearchParams();
  const filters = testFiltersFromParams(params);
  const page = useTestPage(queryFromTestFilters(filters));
  const series = useSeriesOptions();

  const [text, setText] = useState(filters.search);
  const debounced = useDebouncedValue(text, 350);
  const latest = useRef(filters.search);
  latest.current = filters.search;

  function change(patch: Partial<TestFilters>): void {
    setParams(paramsFromTestFilters({ ...filters, ...patch }), { replace: true });
  }

  useEffect(() => {
    if (debounced.trim() !== latest.current.trim()) change({ search: debounced, page: 1 });
    // Only a pause in typing should start a search.
  }, [debounced]);

  useEffect(() => {
    setText(filters.search);
  }, [filters.search]);

  const filtered = filters.status !== 'all' || Boolean(filters.seriesId) || Boolean(filters.search.trim());

  const columns: DataColumn<AdminTestRow>[] = [
    {
      id: 'name',
      header: t('admin.tests.col.test'),
      className: 'min-w-56',
      cell: (row) => (
        <div className="min-w-0">
          <Link to={paths.admin.testBuilder(row.id)} className="font-semibold hover:text-primary-text hover:underline">
            {row.name}
          </Link>
          <p className="tabular mt-0.5 text-xs text-muted-foreground">{row.id}</p>
        </div>
      ),
    },
    { id: 'series', header: t('admin.tests.col.series'), cell: (row) => row.seriesName },
    { id: 'opens', header: t('admin.tests.col.opens'), cell: (row) => <span className="whitespace-nowrap">{row.opensAt ? formatDateTime(row.opensAt) : t('admin.tests.noDate')}</span> },
    { id: 'duration', header: t('admin.tests.col.duration'), align: 'right', cell: (row) => <span className="tabular whitespace-nowrap">{t('admin.tests.minutes', { count: row.durationMinutes })}</span> },
    {
      id: 'questions',
      header: t('admin.tests.col.questions'),
      align: 'right',
      cell: (row) => {
        const short = row.addedQuestions < row.totalQuestions;
        return (
          <span className="tabular inline-flex items-center justify-end gap-1 whitespace-nowrap">
            {short ? <AlertTriangle className="size-3.5 text-warning-text" aria-hidden="true" /> : null}
            <span className={short ? 'font-semibold text-warning-text' : undefined}>{t('admin.tests.addedOf', { added: row.addedQuestions, total: row.totalQuestions })}</span>
            {short ? <span className="sr-only">{t('admin.tests.incomplete')}</span> : null}
          </span>
        );
      },
    },
    { id: 'registered', header: t('admin.tests.col.registered'), align: 'right', cell: (row) => <span className="tabular">{formatNumber(row.registered)}</span> },
    { id: 'status', header: t('admin.tests.col.status'), cell: (row) => <TestStatusBadge status={row.status} review={row.reviewStatus} /> },
    { id: 'by', header: t('admin.tests.col.updatedBy'), cell: (row) => <span className="whitespace-nowrap">{row.updatedBy}</span> },
  ];

  return (
    <div className="space-y-4">
      <PageHeader
        title={t('nav.testsAdmin')}
        description={t('admin.tests.description')}
        actions={
          <Button asChild>
            <Link to={paths.admin.testNew}>
              <Plus aria-hidden="true" />
              {t('admin.tests.create')}
            </Link>
          </Button>
        }
      />

      <FilterChips<StatusChoice>
        label={t('admin.tests.statusFilter')}
        value={filters.status}
        onChange={(status) => change({ status, page: 1 })}
        options={[
          { value: 'all', label: t('admin.tests.status.all') },
          { value: 'draft', label: t('admin.tests.status.draft') },
          { value: 'to-check', label: t('admin.tests.status.to-check') },
          { value: 'approved', label: t('admin.tests.status.approved') },
          { value: 'scheduled', label: t('admin.tests.status.scheduled') },
          { value: 'live', label: t('admin.tests.status.live') },
          { value: 'ended', label: t('admin.tests.status.ended') },
        ]}
      />

      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
        <div className="space-y-1.5">
          <Label htmlFor="tests-search">{t('admin.tests.search')}</Label>
          <div className="relative">
            <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
            <Input id="tests-search" type="search" className="pl-9" value={text} placeholder={t('admin.tests.searchPlaceholder')} onChange={(event) => setText(event.target.value)} />
          </div>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="tests-series">{t('admin.tests.seriesFilter')}</Label>
          <Select id="tests-series" value={filters.seriesId} onChange={(event) => change({ seriesId: event.target.value, page: 1 })} disabled={series.isPending}>
            <option value="">{t('admin.tests.allSeries')}</option>
            {(series.data ?? []).map((option) => (
              <option key={option.id} value={option.id}>
                {option.name}
              </option>
            ))}
          </Select>
        </div>
      </div>

      <DataTable<AdminTestRow>
        caption={t('admin.tests.caption')}
        columns={columns}
        rows={page.data?.items}
        getRowId={(row) => row.id}
        isLoading={page.isPending}
        error={page.isError ? page.error : undefined}
        onRetry={() => void page.refetch()}
        minWidth={980}
        emptyTitle={filtered ? t('admin.tests.noMatchTitle') : t('admin.tests.emptyTitle')}
        emptyDescription={filtered ? t('admin.tests.noMatchText') : t('admin.tests.emptyText')}
        emptyAction={
          filtered ? (
            <Button
              variant="secondary"
              onClick={() => {
                setParams(new URLSearchParams(), { replace: true });
              }}
            >
              {t('admin.tests.clearFilters')}
            </Button>
          ) : (
            <Button asChild>
              <Link to={paths.admin.testNew}>{t('admin.tests.create')}</Link>
            </Button>
          )
        }
        server={{
          page: filters.page,
          pageSize: page.data?.pageSize ?? 10,
          total: page.data?.total ?? 0,
          onPageChange: (next) => change({ page: next }),
          isFetching: page.isFetching && !page.isPending,
        }}
      />
    </div>
  );
}
