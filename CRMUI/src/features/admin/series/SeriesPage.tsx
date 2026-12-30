import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Plus } from 'lucide-react';
import { paths } from '@/app/paths';
import { DataTable, type DataColumn } from '@/components/common/DataTable';
import { PageHeader } from '@/components/common/PageHeader';
import { QueryState } from '@/components/common/QueryState';
import { StatCard } from '@/components/common/StatCard';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { getExamPreset } from '@/config/exams';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { formatINR, formatNumber } from '@/lib/format';
import type { AdminSeries, AdminSeriesList } from '@/types';
import { SeriesStatusBadge } from '../components/StatusBadge';
import { useAdminSeries } from '../queries';
import { CouponList } from './components/CouponList';
import { EditSeriesDialog } from './components/EditSeriesDialog';
import { NewCouponDialog } from './components/NewCouponDialog';
import { NewSeriesDialog } from './components/NewSeriesDialog';
import { PricingDialog } from './components/PricingDialog';

function PageSkeleton() {
  return (
    <div aria-hidden="true" className="space-y-4">
      <div className="grid gap-3 sm:grid-cols-3">
        <Skeleton className="h-24 rounded-2xl" />
        <Skeleton className="h-24 rounded-2xl" />
        <Skeleton className="h-24 rounded-2xl" />
      </div>
      <Skeleton className="h-72 rounded-2xl" />
    </div>
  );
}

interface LoadedProps {
  data: AdminSeriesList;
  selectedId: string | null;
  onSelect: (id: string) => void;
  onNew: () => void;
}

function Loaded({ data, selectedId, onSelect, onNew }: LoadedProps) {
  const { t } = useTranslation();
  const [pricing, setPricing] = useState<AdminSeries | null>(null);
  const [editing, setEditing] = useState<AdminSeries | null>(null);
  const [couponFor, setCouponFor] = useState<AdminSeries | null>(null);

  // The series the coupons panel shows. The first one until the person chooses another.
  const selected = data.items.find((series) => series.id === selectedId) ?? data.items[0];
  // The dialogs show the latest version of the series they were opened for.
  const fresh = (series: AdminSeries | null): AdminSeries | null => (series ? (data.items.find((item) => item.id === series.id) ?? series) : null);

  const columns: DataColumn<AdminSeries>[] = [
    {
      id: 'name',
      header: t('admin.series.col.series'),
      className: 'min-w-56',
      sortValue: (row) => row.name,
      cell: (row) => (
        <div className="min-w-0">
          <button
            type="button"
            aria-pressed={selected?.id === row.id}
            onClick={() => onSelect(row.id)}
            className="min-h-8 rounded-md text-left font-semibold hover:text-primary-text hover:underline"
          >
            {row.name}
          </button>
          <p className="text-xs text-muted-foreground">{t('admin.series.examLine', { exam: t(`exam.family.${getExamPreset(row.exam).family}`), summary: row.testSummary })}</p>
          {row.kind === 'previous-year' ? <Badge tone="success">{t('public.series.kind.previous-year')}</Badge> : null}
        </div>
      ),
    },
    {
      id: 'tests',
      header: t('admin.series.col.tests'),
      align: 'right',
      sortValue: (row) => row.testCount,
      cell: (row) => (
        <Link to={`${paths.admin.tests}?series=${row.id}`} className="tabular font-semibold hover:text-primary-text hover:underline">
          {formatNumber(row.testCount)}
          <span className="sr-only"> {t('admin.series.openTests', { name: row.name })}</span>
        </Link>
      ),
    },
    { id: 'price', header: t('admin.series.col.price'), align: 'right', sortValue: (row) => row.price, cell: (row) => <span className="tabular">{row.kind === 'previous-year' ? t('public.series.free') : formatINR(row.price)}</span> },
    { id: 'mrp', header: t('admin.series.col.mrp'), align: 'right', sortValue: (row) => row.mrp, cell: (row) => <span className="tabular text-muted-foreground">{row.kind === 'previous-year' ? '–' : formatINR(row.mrp)}</span> },
    { id: 'enrolled', header: t('admin.series.col.enrolled'), align: 'right', sortValue: (row) => row.enrolled, cell: (row) => <span className="tabular">{formatNumber(row.enrolled)}</span> },
    { id: 'status', header: t('admin.series.col.status'), sortValue: (row) => row.status, cell: (row) => <SeriesStatusBadge status={row.status} /> },
    {
      id: 'actions',
      header: t('admin.series.col.actions'),
      hideHeader: true,
      align: 'right',
      cell: (row) => (
        <div className="flex justify-end gap-1">
          {row.kind === 'previous-year' ? null : (
            <Button variant="secondary" size="sm" onClick={() => setPricing(row)}>
              {t('admin.series.editPricing')}
              <span className="sr-only"> {row.name}</span>
            </Button>
          )}
          <Button variant="ghost" size="sm" onClick={() => setEditing(row)}>
            {t('admin.series.edit.button')}
            <span className="sr-only"> {row.name}</span>
          </Button>
        </div>
      ),
    },
  ];

  return (
    <div className="space-y-4">
      <div className="grid gap-3 sm:grid-cols-3">
        <StatCard label={t('admin.series.stat.series')} value={formatNumber(data.summary.seriesCount)} />
        <StatCard label={t('admin.series.stat.enrolments')} value={formatNumber(data.summary.enrolments)} />
        <StatCard label={t('admin.series.stat.earned')} value={formatINR(data.summary.earnedThisYear)} tone="success" />
      </div>

      <DataTable<AdminSeries>
        caption={t('admin.series.caption')}
        columns={columns}
        rows={data.items}
        getRowId={(row) => row.id}
        pagination={false}
        minWidth={880}
        rowClassName={(row) => (selected?.id === row.id ? 'bg-primary-soft' : undefined)}
        emptyTitle={t('admin.series.emptyTitle')}
        emptyDescription={t('admin.series.emptyText')}
        emptyAction={<Button onClick={onNew}>{t('admin.series.new.button')}</Button>}
      />

      {selected && selected.kind !== 'previous-year' ? <CouponList series={selected} onNew={() => setCouponFor(selected)} /> : null}

      <PricingDialog series={fresh(pricing)} onClose={() => setPricing(null)} />
      <EditSeriesDialog series={fresh(editing)} onClose={() => setEditing(null)} />
      <NewCouponDialog series={fresh(couponFor)} onClose={() => setCouponFor(null)} />
    </div>
  );
}

export function SeriesPage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.seriesAndPricing'));
  const query = useAdminSeries();
  const [newOpen, setNewOpen] = useState(false);
  const [selectedId, setSelectedId] = useState<string | null>(null);

  return (
    <div className="space-y-4">
      <PageHeader
        title={t('nav.seriesAndPricing')}
        description={t('admin.series.description')}
        actions={
          <Button onClick={() => setNewOpen(true)}>
            <Plus aria-hidden="true" />
            {t('admin.series.new.button')}
          </Button>
        }
      />
      <QueryState query={query} skeleton={<PageSkeleton />}>
        {(data) => <Loaded data={data} selectedId={selectedId} onSelect={setSelectedId} onNew={() => setNewOpen(true)} />}
      </QueryState>
      <NewSeriesDialog open={newOpen} onOpenChange={setNewOpen} onCreated={(created) => setSelectedId(created.id)} />
    </div>
  );
}
