import { useRef, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Plus, Users } from 'lucide-react';
import { EmptyState } from '@/components/common/EmptyState';
import { ErrorState } from '@/components/common/ErrorState';
import { PageHeader } from '@/components/common/PageHeader';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Progress } from '@/components/ui/progress';
import { Skeleton } from '@/components/ui/skeleton';
import { cn } from '@/lib/cn';
import { useAuth } from '@/hooks/useAuth';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { formatNumber } from '@/lib/format';
import { isAdmin } from '@/lib/permissions';
import type { Batch } from '@/types';
import { useBatch, useBatches, useSeriesOptions } from '../queries';
import { AddToBatchDialog } from './components/AddToBatchDialog';
import { BatchDetailPanel } from './components/BatchDetailPanel';
import { NewBatchDialog } from './components/NewBatchDialog';

function ListSkeleton() {
  return (
    <div aria-hidden="true" className="space-y-3">
      {Array.from({ length: 4 }, (_, index) => (
        <Skeleton key={index} className="h-24 rounded-2xl" />
      ))}
    </div>
  );
}

function BatchCard({ batch, selected, onSelect }: { batch: Batch; selected: boolean; onSelect: () => void }) {
  const { t } = useTranslation();
  const percent = batch.seats === 0 ? 0 : (batch.seatsFilled / batch.seats) * 100;
  return (
    <button
      type="button"
      aria-pressed={selected}
      onClick={onSelect}
      className={cn('w-full space-y-2 rounded-2xl border-2 p-3 text-left transition-colors hover:bg-muted', selected ? 'border-primary bg-primary-soft' : 'border-border bg-card')}
    >
      <span className="flex items-start justify-between gap-2">
        <span className="font-bold">{batch.name}</span>
        <span className="shrink-0 rounded-full bg-muted px-2 py-0.5 text-xs font-semibold">{t(`exam.family.${batch.exam}`)}</span>
      </span>
      <span className="block text-xs text-muted-foreground">{batch.schedule}</span>
      <span className="block text-xs text-muted-foreground">{t('admin.batches.teacher', { name: batch.teacherName })}</span>
      <Progress value={percent} label={t('admin.batches.seatsLabel', { name: batch.name })} />
      <span className="tabular block text-xs font-semibold">{t('admin.batches.seatsOf', { filled: formatNumber(batch.seatsFilled), seats: formatNumber(batch.seats) })}</span>
    </button>
  );
}

export function BatchesPage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.batches'));

  const { user } = useAuth();
  // Teachers can look at their batches. Opening a batch and adding students belong to the institute admin.
  const canManage = isAdmin(user?.role);
  const [params, setParams] = useSearchParams();
  const list = useBatches();
  const series = useSeriesOptions();
  const [newOpen, setNewOpen] = useState(false);
  const [addOpen, setAddOpen] = useState(false);
  const headingRef = useRef<HTMLHeadingElement>(null);

  const wanted = params.get('batch');
  const items = list.data?.items ?? [];
  const selectedId = items.find((batch) => batch.id === wanted)?.id ?? items[0]?.id;
  const detail = useBatch(selectedId);

  function select(id: string): void {
    setParams({ batch: id }, { replace: true });
    // On a phone the details are below the list, so the focus moves to them.
    window.setTimeout(() => headingRef.current?.focus(), 0);
  }

  return (
    <div className="space-y-4">
      <PageHeader
        title={t('nav.batches')}
        {...(list.data ? { description: t('admin.batches.summary', { batches: formatNumber(items.length), students: formatNumber(list.data.totalStudents) }) } : {})}
        {...(canManage
          ? {
              actions: (
                <Button onClick={() => setNewOpen(true)}>
                  <Plus aria-hidden="true" />
                  {t('admin.batches.new.button')}
                </Button>
              ),
            }
          : {})}
      />

      {list.isPending ? (
        <div role="status" aria-label={t('common.loading')}>
          <ListSkeleton />
        </div>
      ) : list.isError ? (
        <ErrorState error={list.error} onRetry={() => void list.refetch()} />
      ) : items.length === 0 ? (
        <Card>
          <EmptyState
            icon={<Users />}
            title={t('admin.batches.emptyTitle')}
            description={t('admin.batches.emptyText')}
            {...(canManage ? { action: <Button onClick={() => setNewOpen(true)}>{t('admin.batches.new.button')}</Button> } : {})}
          />
        </Card>
      ) : (
        <div className="grid gap-4 lg:grid-cols-[minmax(0,380px)_minmax(0,1fr)]">
          <ul aria-label={t('admin.batches.listLabel')} className="space-y-3">
            {items.map((batch) => (
              <li key={batch.id}>
                <BatchCard batch={batch} selected={batch.id === selectedId} onSelect={() => select(batch.id)} />
              </li>
            ))}
          </ul>

          <div aria-live="polite">
            {detail.isPending ? (
              <div role="status" aria-label={t('common.loading')} className="space-y-3">
                <Skeleton className="h-24 rounded-2xl" />
                <Skeleton className="h-64 rounded-2xl" />
              </div>
            ) : detail.isError ? (
              <ErrorState error={detail.error} onRetry={() => void detail.refetch()} />
            ) : (
              <BatchDetailPanel ref={headingRef} batch={detail.data} canManage={canManage} onAddStudents={() => setAddOpen(true)} />
            )}
          </div>
        </div>
      )}

      <NewBatchDialog open={newOpen} onOpenChange={setNewOpen} series={series.data ?? []} onCreated={(batch) => setParams({ batch: batch.id }, { replace: true })} />
      <AddToBatchDialog batch={addOpen && detail.data ? detail.data : null} onClose={() => setAddOpen(false)} />
    </div>
  );
}
