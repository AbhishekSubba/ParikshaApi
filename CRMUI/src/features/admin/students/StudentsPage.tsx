import { useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Download, FileSpreadsheet, Info, Plus, Search } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { paths } from '@/app/paths';
import { DataTable, type DataColumn } from '@/components/common/DataTable';
import { PageHeader } from '@/components/common/PageHeader';
import { Avatar } from '@/components/ui/avatar';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { useDebouncedValue } from '@/hooks/useDebouncedValue';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { downloadTextFile } from '@/lib/download';
import { formatDay, formatNumber, formatTime } from '@/lib/format';
import type { Student } from '@/types';
import { StudentStatusBadge } from '../components/StatusBadge';
import { useBatches, useExportStudents, useSeriesOptions, useStudentPage } from '../queries';
import { AddStudentDialog } from './components/AddStudentDialog';
import {
  filterQueryOf,
  hasStudentFilters,
  paramsFromStudentFilters,
  queryFromStudentFilters,
  studentFiltersFromParams,
  studentStatuses,
  type StudentFilters,
} from './lib/filters';
import { lastActiveOf } from './lib/lastActive';

function LastActiveCell({ iso }: { iso: string | null }) {
  const { t } = useTranslation();
  const value = lastActiveOf(iso, new Date());
  switch (value.kind) {
    case 'never':
      return <span className="text-muted-foreground">{t('admin.students.lastActive.never')}</span>;
    case 'today':
      return <span className="whitespace-nowrap">{t('admin.students.lastActive.today', { time: formatTime(value.at).toLowerCase() })}</span>;
    case 'yesterday':
      return <span className="whitespace-nowrap">{t('admin.students.lastActive.yesterday')}</span>;
    case 'days':
      return <span className="whitespace-nowrap">{t('admin.students.lastActive.days', { count: value.days })}</span>;
    case 'date':
      return <span className="whitespace-nowrap">{formatDay(value.at)}</span>;
  }
}

export function StudentsPage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.students'));

  const [params, setParams] = useSearchParams();
  const filters = studentFiltersFromParams(params);
  const page = useStudentPage(queryFromStudentFilters(filters));
  const batches = useBatches();
  const series = useSeriesOptions();
  const exportCsv = useExportStudents();
  const [addOpen, setAddOpen] = useState(false);

  const [text, setText] = useState(filters.search);
  const debounced = useDebouncedValue(text, 350);
  const latest = useRef(filters.search);
  latest.current = filters.search;

  function change(patch: Partial<StudentFilters>): void {
    setParams(paramsFromStudentFilters({ ...filters, ...patch }), { replace: true });
  }

  useEffect(() => {
    if (debounced.trim() !== latest.current.trim()) change({ search: debounced, page: 1 });
    // Only a pause in typing should start a search.
  }, [debounced]);

  useEffect(() => {
    setText(filters.search);
  }, [filters.search]);

  function downloadAll(): void {
    exportCsv.mutate(filterQueryOf(filters), {
      onSuccess: (csv) => {
        downloadTextFile('students.csv', csv);
        toast.success(t('admin.students.exported'));
      },
      onError: (error) => toast.error(errorMessage(error)),
    });
  }

  const totals = page.data?.totals;
  const filtered = hasStudentFilters(filters);

  const columns: DataColumn<Student>[] = [
    {
      id: 'name',
      header: t('admin.students.col.student'),
      sortable: true,
      className: 'min-w-56',
      cell: (row) => (
        <div className="flex items-center gap-3">
          <Avatar name={row.name} />
          <div className="min-w-0">
            <p className="font-semibold">{row.name}</p>
            <p className="break-all text-xs text-muted-foreground">{row.email}</p>
          </div>
        </div>
      ),
    },
    {
      id: 'batch',
      header: t('admin.students.col.batch'),
      cell: (row) =>
        row.batchName ? (
          row.batchName
        ) : (
          <>
            <span aria-hidden="true">–</span>
            <span className="sr-only">{t('admin.students.noBatch')}</span>
          </>
        ),
    },
    { id: 'series', header: t('admin.students.col.series'), cell: (row) => (row.seriesNames.length > 0 ? row.seriesNames.join(', ') : <span aria-hidden="true">–</span>) },
    { id: 'testsTaken', header: t('admin.students.col.tests'), sortable: true, align: 'right', cell: (row) => <span className="tabular">{formatNumber(row.testsTaken)}</span> },
    {
      id: 'avgPercentile',
      header: t('admin.students.col.percentile'),
      sortable: true,
      align: 'right',
      cell: (row) =>
        row.avgPercentile === null ? (
          <>
            <span aria-hidden="true">–</span>
            <span className="sr-only">{t('admin.students.noTests')}</span>
          </>
        ) : (
          <span className="tabular">{row.avgPercentile.toFixed(1)}</span>
        ),
    },
    { id: 'lastActiveAt', header: t('admin.students.col.lastActive'), sortable: true, cell: (row) => <LastActiveCell iso={row.lastActiveAt} /> },
    { id: 'status', header: t('admin.students.col.status'), cell: (row) => <StudentStatusBadge status={row.status} /> },
  ];

  return (
    <div className="space-y-4">
      <PageHeader
        title={t('nav.students')}
        {...(totals ? { description: t('admin.students.summary', { total: formatNumber(totals.students), active: formatNumber(totals.activeLast7Days) }) } : {})}
        actions={
          <>
            <Button asChild variant="secondary">
              <Link to={paths.admin.studentImport}>
                <FileSpreadsheet aria-hidden="true" />
                {t('admin.questions.import')}
              </Link>
            </Button>
            <Button variant="secondary" onClick={downloadAll} loading={exportCsv.isPending}>
              <Download aria-hidden="true" />
              {t('admin.students.export')}
            </Button>
            <Button onClick={() => setAddOpen(true)}>
              <Plus aria-hidden="true" />
              {t('admin.students.add.button')}
            </Button>
          </>
        }
      />

      <p role="note" className="flex items-start gap-2 rounded-xl bg-primary-soft p-3 text-sm text-primary-text">
        <Info className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
        {t('admin.students.gmailNote')}
      </p>

      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
        <div className="space-y-1.5 sm:col-span-2 lg:col-span-1">
          <Label htmlFor="students-search">{t('admin.students.search')}</Label>
          <div className="relative">
            <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
            <Input id="students-search" type="search" className="pl-9" value={text} placeholder={t('admin.students.searchPlaceholder')} onChange={(event) => setText(event.target.value)} />
          </div>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="students-batch">{t('admin.students.filter.batch')}</Label>
          <Select id="students-batch" value={filters.batchId} onChange={(event) => change({ batchId: event.target.value, page: 1 })} disabled={batches.isPending}>
            <option value="">{t('admin.students.filter.allBatches')}</option>
            {(batches.data?.items ?? []).map((batch) => (
              <option key={batch.id} value={batch.id}>
                {batch.name}
              </option>
            ))}
          </Select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="students-series">{t('admin.students.filter.series')}</Label>
          <Select id="students-series" value={filters.seriesId} onChange={(event) => change({ seriesId: event.target.value, page: 1 })} disabled={series.isPending}>
            <option value="">{t('admin.students.filter.allSeries')}</option>
            {(series.data ?? []).map((option) => (
              <option key={option.id} value={option.id}>
                {option.name}
              </option>
            ))}
          </Select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="students-city">{t('admin.students.filter.city')}</Label>
          <Select id="students-city" value={filters.city} onChange={(event) => change({ city: event.target.value, page: 1 })}>
            <option value="">{t('admin.students.filter.allCities')}</option>
            {(page.data?.cities ?? []).map((city) => (
              <option key={city} value={city}>
                {city}
              </option>
            ))}
          </Select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="students-status">{t('admin.students.filter.status')}</Label>
          <Select
            id="students-status"
            value={filters.status}
            onChange={(event) => change({ status: studentStatuses.find((status) => status === event.target.value) ?? '', page: 1 })}
          >
            <option value="">{t('admin.students.filter.allStatuses')}</option>
            {studentStatuses.map((status) => (
              <option key={status} value={status}>
                {t(`admin.students.status.${status}`)}
              </option>
            ))}
          </Select>
        </div>
      </div>

      <DataTable<Student>
        caption={t('admin.students.caption')}
        columns={columns}
        rows={page.data?.items}
        getRowId={(row) => row.id}
        isLoading={page.isPending}
        error={page.isError ? page.error : undefined}
        onRetry={() => void page.refetch()}
        minWidth={980}
        emptyTitle={filtered ? t('admin.students.noMatchTitle') : t('admin.students.emptyTitle')}
        emptyDescription={filtered ? t('admin.students.noMatchText') : t('admin.students.emptyText')}
        emptyAction={
          filtered ? (
            <Button variant="secondary" onClick={() => setParams(new URLSearchParams(), { replace: true })}>
              {t('admin.questions.clearFilters')}
            </Button>
          ) : (
            <Button onClick={() => setAddOpen(true)}>{t('admin.students.add.button')}</Button>
          )
        }
        server={{
          page: filters.page,
          pageSize: page.data?.pageSize ?? 10,
          total: page.data?.total ?? 0,
          sort: filters.sort,
          onSortChange: (sort) => change({ sort, page: 1 }),
          onPageChange: (next) => change({ page: next }),
          isFetching: page.isFetching && !page.isPending,
        }}
      />

      <AddStudentDialog open={addOpen} onOpenChange={setAddOpen} batches={batches.data?.items ?? []} series={series.data ?? []} />
    </div>
  );
}
