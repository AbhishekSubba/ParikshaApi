import { useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Download, MessageCircle, Search } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { paths } from '@/app/paths';
import { DataTable, type DataColumn } from '@/components/common/DataTable';
import { PageHeader } from '@/components/common/PageHeader';
import { StatCard } from '@/components/common/StatCard';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { feeStatuses } from '@/config/crm';
import { LOCALE, TIME_ZONE } from '@/config/constants';
import { useAuth } from '@/hooks/useAuth';
import { useDebouncedValue } from '@/hooks/useDebouncedValue';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { downloadTextFile } from '@/lib/download';
import { formatCompactINR, formatDay, formatINR, formatNumber } from '@/lib/format';
import { todayIst } from '@/lib/ist';
import { can } from '@/lib/permissions';
import type { FeeRow } from '@/types';
import { FeePlanPanel } from './components/FeePlanPanel';
import { FeeStatusBadge } from './components/FeeStatusBadge';
import { FEE_PAGE_SIZE, feeFiltersFromParams, hasFeeFilters, paramsFromFeeFilters, queryFromFeeFilters, type FeeFilters } from './lib/feeFilters';
import { useExportFees, useFeePage } from './queries';

const monthFormat = new Intl.DateTimeFormat(LOCALE, { month: 'long', year: 'numeric', timeZone: TIME_ZONE });

export function FeesPage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.fees'));

  const { user } = useAuth();
  const canCollect = user ? can(user.role, 'collect-fees') : false;
  const canRemind = user ? can(user.role, 'send-whatsapp') : false;

  const [params, setParams] = useSearchParams();
  const filters = feeFiltersFromParams(params);
  const query = queryFromFeeFilters(filters);
  const page = useFeePage(query);
  const exporter = useExportFees();
  const panel = useRef<HTMLDivElement>(null);

  const [text, setText] = useState(filters.search);
  const debounced = useDebouncedValue(text, 350);
  const latest = useRef(filters.search);
  latest.current = filters.search;

  function change(patch: Partial<FeeFilters>): void {
    setParams(paramsFromFeeFilters({ ...filters, ...patch }), { replace: true });
  }

  useEffect(() => {
    if (debounced.trim() !== latest.current.trim()) change({ search: debounced, page: 1 });
    // Only a pause in typing should start a search.
  }, [debounced]);

  useEffect(() => {
    setText(filters.search);
  }, [filters.search]);

  // On a phone the instalments sit below the table, so bring them into view when a student is chosen.
  useEffect(() => {
    if (filters.student) panel.current?.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
  }, [filters.student]);

  function exportStatement(): void {
    exporter.mutate(
      { ...query, page: 1, pageSize: 10_000 },
      {
        onSuccess: (csv) => {
          downloadTextFile(`fee-statement-${todayIst()}.csv`, csv);
          toast.success(t('crm.fees.exported'));
        },
        onError: (error) => toast.error(errorMessage(error)),
      },
    );
  }

  const data = page.data;
  const summary = data?.summary;
  const filtered = hasFeeFilters(filters);

  const columns: DataColumn<FeeRow>[] = [
    {
      id: 'student',
      header: t('crm.fees.col.student'),
      className: 'min-w-48',
      cell: (row) => (
        <div className="min-w-0">
          <button
            type="button"
            aria-pressed={filters.student === row.studentId}
            onClick={() => change({ student: filters.student === row.studentId ? '' : row.studentId })}
            className="min-h-6 text-left font-semibold text-foreground underline-offset-2 hover:underline"
          >
            {row.studentName}
          </button>
          <p className="text-xs text-muted-foreground">{row.batchName}</p>
        </div>
      ),
    },
    {
      id: 'paid',
      header: t('crm.fees.col.paid'),
      cell: (row) => (
        <div className="tabular">
          {formatINR(row.paid)}
          <p className="text-xs text-muted-foreground">{t('crm.fees.ofTotal', { total: formatINR(row.totalFee) })}</p>
        </div>
      ),
    },
    { id: 'balance', header: t('crm.fees.col.balance'), align: 'right', cell: (row) => <span className="tabular font-semibold">{formatINR(row.balance)}</span> },
    {
      id: 'next',
      header: t('crm.fees.col.next'),
      cell: (row) => (row.next ? <span className="tabular whitespace-nowrap">{t('crm.fees.nextLine', { amount: formatINR(row.next.amount), date: formatDay(row.next.dueOn) })}</span> : t('crm.fees.noNext')),
    },
    { id: 'status', header: t('crm.fees.col.status'), cell: (row) => <FeeStatusBadge status={row.status} /> },
  ];

  return (
    <div className="space-y-4">
      <PageHeader
        title={t('crm.fees.title')}
        {...(summary ? { description: t('crm.fees.subtitle', { month: monthFormat.format(new Date()), count: summary.studentsOnPlans }) } : {})}
        actions={
          <>
            <Button variant="secondary" onClick={exportStatement} loading={exporter.isPending}>
              <Download aria-hidden="true" />
              {t('crm.fees.export')}
            </Button>
            {canRemind ? (
              <Button asChild variant="secondary">
                <Link to={`${paths.crm.whatsapp}?campaign=overdue`}>
                  <MessageCircle aria-hidden="true" />
                  {t('crm.fees.remindAll')}
                </Link>
              </Button>
            ) : null}
          </>
        }
      />

      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          label={t('crm.fees.stat.collected')}
          value={summary ? formatCompactINR(summary.collectedThisMonth) : '–'}
          hint={summary ? t('crm.fees.stat.payments', { count: summary.paymentsThisMonth }) : undefined}
          tone="success"
          isLoading={page.isPending}
        />
        <StatCard
          label={t('crm.fees.stat.dueWeek')}
          value={summary ? formatCompactINR(summary.dueThisWeek) : '–'}
          hint={summary ? t('crm.fees.stat.students', { count: summary.dueThisWeekStudents }) : undefined}
          isLoading={page.isPending}
        />
        <StatCard
          label={t('crm.fees.stat.overdue')}
          value={summary ? formatCompactINR(summary.overdue) : '–'}
          hint={summary ? t('crm.fees.stat.students', { count: summary.overdueStudents }) : undefined}
          tone={summary && summary.overdue > 0 ? 'danger' : 'default'}
          isLoading={page.isPending}
        />
        <StatCard
          label={t('crm.fees.stat.balance')}
          value={summary ? formatCompactINR(summary.totalBalance) : '–'}
          hint={summary ? t('crm.fees.stat.allPlans', { total: formatNumber(summary.studentsOnPlans) }) : undefined}
          isLoading={page.isPending}
        />
      </div>

      <div className="grid items-start gap-4 xl:grid-cols-[minmax(0,1fr)_23rem]">
        <section aria-label={t('crm.fees.tableLabel')} className="min-w-0 space-y-3">
          <div className="grid gap-3 sm:grid-cols-[minmax(0,1.4fr)_repeat(2,minmax(0,1fr))]">
            <div className="space-y-1.5">
              <Label htmlFor="fees-search">{t('crm.fees.search')}</Label>
              <div className="relative">
                <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
                <Input id="fees-search" type="search" className="pl-9" value={text} placeholder={t('crm.fees.searchPlaceholder')} onChange={(event) => setText(event.target.value)} />
              </div>
            </div>
            <div className="space-y-1.5">
              <Label htmlFor="fees-batch">{t('crm.fees.batch')}</Label>
              <Select id="fees-batch" value={filters.batchId} onChange={(event) => change({ batchId: event.target.value, page: 1 })}>
                <option value="">{t('crm.fees.allBatches')}</option>
                {(data?.batches ?? []).map((batch) => (
                  <option key={batch.id} value={batch.id}>
                    {batch.name}
                  </option>
                ))}
              </Select>
            </div>
            <div className="space-y-1.5">
              <Label htmlFor="fees-status">{t('crm.fees.statusFilter')}</Label>
              <Select id="fees-status" value={filters.status} onChange={(event) => change({ status: feeStatuses.find((item) => item === event.target.value) ?? '', page: 1 })}>
                <option value="">{t('crm.fees.allStatuses')}</option>
                {feeStatuses.map((item) => (
                  <option key={item} value={item}>
                    {t(`crm.fees.status.${item}`)}
                  </option>
                ))}
              </Select>
            </div>
          </div>

          <DataTable<FeeRow>
            caption={t('crm.fees.caption')}
            columns={columns}
            rows={data?.items}
            getRowId={(row) => row.studentId}
            isLoading={page.isPending}
            error={page.isError ? page.error : undefined}
            onRetry={() => void page.refetch()}
            minWidth={720}
            emptyTitle={filtered ? t('crm.fees.noMatchTitle') : t('crm.fees.emptyTitle')}
            emptyDescription={filtered ? t('crm.fees.noMatchText') : t('crm.fees.emptyText')}
            emptyAction={
              filtered ? (
                <Button variant="secondary" onClick={() => setParams(new URLSearchParams(), { replace: true })}>
                  {t('crm.leads.clearFilters')}
                </Button>
              ) : undefined
            }
            rowClassName={(row) => (row.studentId === filters.student ? 'bg-primary-soft' : undefined)}
            server={{
              page: filters.page,
              pageSize: data?.pageSize ?? FEE_PAGE_SIZE,
              total: data?.total ?? 0,
              onPageChange: (next) => change({ page: next }),
              isFetching: page.isFetching && !page.isPending,
            }}
          />
        </section>

        <div ref={panel} className="min-w-0">
          {filters.student ? (
            <FeePlanPanel key={filters.student} studentId={filters.student} canCollect={canCollect} canRemind={canRemind} onClose={() => change({ student: '' })} />
          ) : (
            <Card className="hidden p-6 text-center text-sm text-muted-foreground xl:block">{t('crm.fees.pick')}</Card>
          )}
        </div>
      </div>
    </div>
  );
}
