import { useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { CalendarClock, Plus, Search } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { paths } from '@/app/paths';
import { DataTable, type DataColumn } from '@/components/common/DataTable';
import { FilterChips } from '@/components/common/FilterChips';
import { KanbanBoard } from '@/components/common/KanbanBoard';
import { PageHeader } from '@/components/common/PageHeader';
import { QueryState } from '@/components/common/QueryState';
import { EmptyState } from '@/components/common/EmptyState';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { Skeleton } from '@/components/ui/skeleton';
import { leadSources, leadStages } from '@/config/crm';
import { examFamilies } from '@/config/exams';
import { useAuth } from '@/hooks/useAuth';
import { useDebouncedValue } from '@/hooks/useDebouncedValue';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { cn } from '@/lib/cn';
import { formatCompactINR, formatDate, formatINR } from '@/lib/format';
import { can } from '@/lib/permissions';
import type { LeadStage, LeadSummary } from '@/types';
import { AddLeadDialog } from './components/AddLeadDialog';
import { FollowUpChip } from './components/FollowUpChip';
import { LeadCard } from './components/LeadCard';
import { LostReasonDialog } from './components/LostReasonDialog';
import { StageBadge } from './components/StageBadge';
import { interestText } from './components/text';
import {
  hasLeadFilters,
  leadFiltersFromParams,
  paramsFromLeadFilters,
  queryFromLeadFilters,
  type LeadFilters,
  type LeadView,
} from './lib/filters';
import { followUpWhen } from './lib/followUpWhen';
import { useCounsellors, useLeadList, useMoveLead } from './queries';

function BoardSkeleton() {
  return (
    <div className="flex gap-3.5 overflow-hidden pb-3">
      {leadStages.map((stage) => (
        <div key={stage} className="w-[17rem] flex-none space-y-2.5 rounded-2xl bg-muted p-2.5">
          <Skeleton className="h-5 w-28" />
          <Skeleton className="h-28 w-full" />
          <Skeleton className="h-28 w-full" />
        </div>
      ))}
    </div>
  );
}

export function LeadsPage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.leads'));

  const { user } = useAuth();
  const canEdit = user ? can(user.role, 'edit-leads') : false;

  const [params, setParams] = useSearchParams();
  const filters = leadFiltersFromParams(params);
  const list = useLeadList(queryFromLeadFilters(filters));
  const counsellors = useCounsellors();
  const move = useMoveLead();
  const [addOpen, setAddOpen] = useState(false);
  const [lostFor, setLostFor] = useState<LeadSummary | null>(null);

  const [text, setText] = useState(filters.search);
  const debounced = useDebouncedValue(text, 350);
  const latest = useRef(filters.search);
  latest.current = filters.search;

  function change(patch: Partial<LeadFilters>): void {
    setParams(paramsFromLeadFilters({ ...filters, ...patch }), { replace: true });
  }

  useEffect(() => {
    if (debounced.trim() !== latest.current.trim()) change({ search: debounced });
    // Only a pause in typing should start a search.
  }, [debounced]);

  useEffect(() => {
    setText(filters.search);
  }, [filters.search]);

  function moveLead(lead: LeadSummary, to: string): void {
    const stage = leadStages.find((item) => item === to);
    if (!stage || stage === lead.stage) return;
    if (stage === 'lost') {
      setLostFor(lead);
      return;
    }
    move.mutate(
      { id: lead.id, request: { stage } },
      {
        onSuccess: () => toast.success(t('crm.board.moved', { name: lead.name, stage: t(`crm.stage.${stage}`) })),
        onError: (error) => toast.error(errorMessage(error)),
      },
    );
  }

  const data = list.data;
  const filtered = hasLeadFilters(filters);
  const view: LeadView = filters.view;

  const columns: DataColumn<LeadSummary>[] = [
    {
      id: 'name',
      header: t('crm.table.lead'),
      sortValue: (row) => row.name.toLowerCase(),
      className: 'min-w-48',
      cell: (row) => (
        <div className="min-w-0">
          <Link to={paths.crm.leadDetail(row.id)} className="font-semibold text-foreground hover:underline">
            {row.name}
          </Link>
          <p className="tabular text-xs text-muted-foreground">{row.phoneMasked}</p>
        </div>
      ),
    },
    { id: 'interest', header: t('crm.table.interest'), sortValue: (row) => interestText(t, row.interest), cell: (row) => interestText(t, row.interest) },
    { id: 'stage', header: t('crm.table.stage'), sortValue: (row) => leadStages.indexOf(row.stage), cell: (row) => <StageBadge stage={row.stage} /> },
    { id: 'source', header: t('crm.table.source'), sortValue: (row) => t(`crm.source.${row.source}`), cell: (row) => t(`crm.source.${row.source}`) },
    { id: 'counsellor', header: t('crm.table.counsellor'), sortValue: (row) => row.counsellorName, cell: (row) => row.counsellorName },
    {
      id: 'followUp',
      header: t('crm.table.followUp'),
      sortValue: (row) => row.nextFollowUpAt ?? '9999',
      cell: (row) => (row.stage === 'admitted' || row.stage === 'lost' ? <span aria-hidden="true">–</span> : <FollowUpChip iso={row.nextFollowUpAt} />),
    },
    {
      id: 'fee',
      header: t('crm.table.fee'),
      align: 'right',
      sortValue: (row) => row.payable,
      cell: (row) => <span className="tabular">{formatINR(row.payable)}</span>,
    },
    { id: 'created', header: t('crm.table.added'), sortValue: (row) => row.createdAt, cell: (row) => <span className="whitespace-nowrap">{formatDate(row.createdAt)}</span> },
  ];

  const emptyState = (
    <div className="rounded-2xl border bg-card">
      <EmptyState
        title={filtered ? t('crm.leads.noMatchTitle') : t('crm.leads.emptyTitle')}
        description={filtered ? t('crm.leads.noMatchText') : t('crm.leads.emptyText')}
        action={
          filtered ? (
            <Button variant="secondary" onClick={() => setParams(new URLSearchParams(), { replace: true })}>
              {t('crm.leads.clearFilters')}
            </Button>
          ) : canEdit ? (
            <Button onClick={() => setAddOpen(true)}>
              <Plus aria-hidden="true" />
              {t('crm.leads.add')}
            </Button>
          ) : undefined
        }
      />
    </div>
  );

  return (
    <div className="space-y-4">
      <PageHeader
        title={t('nav.leads')}
        {...(data ? { description: t('crm.leads.summary', { count: data.counts.open, fees: formatCompactINR(data.counts.potentialFees) }) } : {})}
        actions={
          <>
            <FilterChips<LeadView>
              label={t('crm.leads.view')}
              value={view}
              onChange={(next) => change({ view: next })}
              options={[
                { value: 'board', label: t('crm.leads.board') },
                { value: 'table', label: t('crm.leads.table') },
              ]}
            />
            {canEdit ? (
              <Button onClick={() => setAddOpen(true)}>
                <Plus aria-hidden="true" />
                {t('crm.leads.add')}
              </Button>
            ) : null}
          </>
        }
      />

      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-[minmax(0,1.4fr)_repeat(3,minmax(0,1fr))_auto]">
        <div className="space-y-1.5 sm:col-span-2 lg:col-span-1">
          <Label htmlFor="leads-search">{t('crm.leads.search')}</Label>
          <div className="relative">
            <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
            <Input id="leads-search" type="search" className="pl-9" value={text} placeholder={t('crm.leads.searchPlaceholder')} onChange={(event) => setText(event.target.value)} />
          </div>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="leads-counsellor">{t('crm.leads.counsellor')}</Label>
          <Select id="leads-counsellor" value={filters.counsellorId} onChange={(event) => change({ counsellorId: event.target.value })} disabled={counsellors.isPending}>
            <option value="">{t('crm.leads.allCounsellors')}</option>
            {(counsellors.data ?? []).map((person) => (
              <option key={person.id} value={person.id}>
                {person.name}
              </option>
            ))}
          </Select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="leads-exam">{t('crm.leads.exam')}</Label>
          <Select id="leads-exam" value={filters.exam} onChange={(event) => change({ exam: examFamilies.find((family) => family === event.target.value) ?? '' })}>
            <option value="">{t('crm.leads.allExams')}</option>
            {examFamilies.map((family) => (
              <option key={family} value={family}>
                {t(`exam.family.${family}`)}
              </option>
            ))}
          </Select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="leads-source">{t('crm.leads.source')}</Label>
          <Select
            id="leads-source"
            value={filters.source}
            onChange={(event) => change({ source: leadSources.find((item) => item === event.target.value) ?? '' })}
          >
            <option value="">{t('crm.leads.anySource')}</option>
            {leadSources.map((item) => (
              <option key={item} value={item}>
                {t(`crm.source.${item}`)}
              </option>
            ))}
          </Select>
        </div>
        <div className="flex items-end">
          <button
            type="button"
            aria-pressed={filters.followUpDue}
            onClick={() => change({ followUpDue: !filters.followUpDue })}
            className={cn(
              'inline-flex min-h-11 w-full items-center justify-center gap-2 whitespace-nowrap rounded-xl border px-4 text-sm transition-colors',
              filters.followUpDue ? 'border-2 border-warning bg-warning-soft font-bold text-warning-text' : 'border-input bg-card font-medium hover:bg-muted',
            )}
          >
            <CalendarClock className="size-4" aria-hidden="true" />
            {t('crm.leads.dueToday', { number: data?.counts.followUpDue ?? 0 })}
          </button>
        </div>
      </div>

      {view === 'board' ? (
        <QueryState query={list} skeleton={<BoardSkeleton />} isEmpty={(result) => result.items.length === 0} empty={emptyState}>
          {(result) => (
            <KanbanBoard<LeadSummary>
              label={t('crm.board.label')}
              columns={leadStages.map((stage: LeadStage) => {
                const items = result.items.filter((lead) => lead.stage === stage);
                return {
                  id: stage,
                  title: t(`crm.stage.${stage}`),
                  summary: formatCompactINR(items.reduce((sum, lead) => sum + lead.payable, 0)),
                  items,
                };
              })}
              getId={(lead) => lead.id}
              renderCard={(lead, controls) => <LeadCard lead={lead} controls={controls} />}
              onMove={(lead, _from, to) => (canEdit ? moveLead(lead, to) : undefined)}
              isLocked={(lead) => !canEdit || lead.stage === 'admitted'}
              emptyText={t('crm.board.emptyColumn')}
              announce={(lead, column) => (column.id === 'lost' ? t('crm.board.askReason', { name: lead.name }) : t('crm.board.moved', { name: lead.name, stage: column.title }))}
            />
          )}
        </QueryState>
      ) : (
        <DataTable<LeadSummary>
          caption={t('crm.table.caption')}
          columns={columns}
          rows={data?.items}
          getRowId={(row) => row.id}
          isLoading={list.isPending}
          error={list.isError ? list.error : undefined}
          onRetry={() => void list.refetch()}
          minWidth={980}
          emptyTitle={filtered ? t('crm.leads.noMatchTitle') : t('crm.leads.emptyTitle')}
          emptyDescription={filtered ? t('crm.leads.noMatchText') : t('crm.leads.emptyText')}
          emptyAction={
            filtered ? (
              <Button variant="secondary" onClick={() => setParams(new URLSearchParams(), { replace: true })}>
                {t('crm.leads.clearFilters')}
              </Button>
            ) : canEdit ? (
              <Button onClick={() => setAddOpen(true)}>{t('crm.leads.add')}</Button>
            ) : undefined
          }
          rowClassName={(row) => (followUpWhen(row.nextFollowUpAt).kind === 'late' && row.stage !== 'admitted' && row.stage !== 'lost' ? 'bg-destructive-soft/40' : undefined)}
        />
      )}

      <AddLeadDialog open={addOpen} onOpenChange={setAddOpen} defaultCounsellorId={user?.role === 'counsellor' ? user.id : ''} />
      <LostReasonDialog lead={lostFor} onClose={() => setLostFor(null)} />
    </div>
  );
}
