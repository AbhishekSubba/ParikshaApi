import { Link, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { AlertCircle, CalendarClock, ChevronLeft, ChevronRight, Check, Clock, Plus } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { paths } from '@/app/paths';
import { DataTable, type DataColumn } from '@/components/common/DataTable';
import { PageHeader } from '@/components/common/PageHeader';
import { QueryState } from '@/components/common/QueryState';
import { StatCard } from '@/components/common/StatCard';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { Skeleton } from '@/components/ui/skeleton';
import { useAuth } from '@/hooks/useAuth';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { cn } from '@/lib/cn';
import { formatDate, formatDay, formatNumber, formatTime } from '@/lib/format';
import { addDays, istDay, mondayOf, todayIst } from '@/lib/ist';
import { can } from '@/lib/permissions';
import type { FollowUp, FollowUpBoard } from '@/types';
import { FollowUpChip } from './components/FollowUpChip';
import { interestText } from './components/text';
import { useCompleteFollowUp, useCounsellors, useFollowUpBoard } from './queries';

function BoardSkeleton() {
  return (
    <div className="space-y-4">
      <div className="grid gap-3 sm:grid-cols-3">
        {[0, 1, 2].map((card) => (
          <Skeleton key={card} className="h-24 w-full rounded-2xl" />
        ))}
      </div>
      <Skeleton className="h-72 w-full rounded-2xl" />
      <Skeleton className="h-56 w-full rounded-2xl" />
    </div>
  );
}

function ItemStatus({ item, today }: { item: FollowUp; today: string }) {
  const { t } = useTranslation();
  if (item.done) {
    return (
      <Badge tone="success">
        <Check className="size-3" aria-hidden="true" />
        {t('crm.followUps.done')}
      </Badge>
    );
  }
  if (istDay(item.dueAt) < today) {
    return (
      <Badge tone="destructive">
        <AlertCircle className="size-3" aria-hidden="true" />
        {t('crm.followUps.overdue')}
      </Badge>
    );
  }
  return <Badge tone="neutral">{t('crm.followUps.toDo')}</Badge>;
}

function WeekGrid({ board, today }: { board: FollowUpBoard; today: string }) {
  const { t } = useTranslation();
  const days = Array.from({ length: 7 }, (_, offset) => addDays(board.weekStart, offset));
  return (
    <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-7">
      {days.map((day) => {
        const items = board.week.filter((item) => istDay(item.dueAt) === day);
        const isToday = day === today;
        return (
          <section key={day} aria-label={formatDay(day)} className={cn('min-w-0 rounded-xl border p-2.5', isToday ? 'border-primary bg-primary-soft' : 'bg-card')}>
            <h3 className={cn('mb-2 flex items-baseline justify-between gap-1 text-sm font-bold', isToday && 'text-primary-text')}>
              <span>{formatDay(day)}</span>
              {isToday ? <span className="text-xs font-semibold">{t('crm.followUps.today')}</span> : null}
            </h3>
            {items.length === 0 ? (
              <p className="text-xs text-muted-foreground">{t('crm.followUps.noneDay')}</p>
            ) : (
              <ul className="space-y-2">
                {items.map((item) => (
                  <li key={item.id} className="rounded-lg border bg-card p-2 text-xs">
                    <p className="tabular font-semibold">
                      {formatTime(item.dueAt).toLowerCase()} · {t(`crm.kind.${item.kind}`)}
                    </p>
                    <Link to={paths.crm.leadDetail(item.leadId)} className="block break-words text-sm font-semibold hover:underline">
                      {item.leadName}
                    </Link>
                    <div className="mt-1">
                      <ItemStatus item={item} today={today} />
                    </div>
                  </li>
                ))}
              </ul>
            )}
          </section>
        );
      })}
    </div>
  );
}

export function FollowUpsPage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.followUps'));

  const { user } = useAuth();
  const canEdit = user ? can(user.role, 'edit-leads') : false;
  const canWhatsApp = user ? can(user.role, 'send-whatsapp') : false;
  const [params, setParams] = useSearchParams();
  const counsellors = useCounsellors();
  const complete = useCompleteFollowUp();

  const today = todayIst();
  const thisMonday = mondayOf(today);
  const asked = params.get('week');
  const weekStart = asked && /^\d{4}-\d{2}-\d{2}$/.test(asked) ? mondayOf(asked) : thisMonday;

  // A counsellor starts with their own leads. An admin starts with everyone's.
  const counsellorParam = params.get('counsellor');
  const counsellorId = counsellorParam === 'all' ? '' : (counsellorParam ?? (user?.role === 'counsellor' ? user.id : ''));

  const board = useFollowUpBoard({ weekStart, ...(counsellorId ? { counsellorId } : {}) });

  function change(next: { week?: string; counsellor?: string }): void {
    const week = next.week ?? weekStart;
    const counsellor = next.counsellor ?? (counsellorId === '' ? 'all' : counsellorId);
    const result = new URLSearchParams();
    if (week !== thisMonday) result.set('week', week);
    const fallback = user?.role === 'counsellor' ? user.id : 'all';
    if (counsellor !== fallback) result.set('counsellor', counsellor);
    setParams(result, { replace: true });
  }

  function markDone(item: FollowUp): void {
    complete.mutate(
      { id: item.id, leadId: item.leadId },
      {
        onSuccess: () => toast.success(t('crm.detail.followUpDone')),
        onError: (error) => toast.error(errorMessage(error)),
      },
    );
  }

  const showing = counsellorId
    ? counsellorId === user?.id
      ? t('crm.followUps.showingMine')
      : t('crm.followUps.showingOne', { name: (counsellors.data ?? []).find((person) => person.id === counsellorId)?.name ?? '' })
    : t('crm.followUps.showingAll');

  const columns: DataColumn<FollowUp>[] = [
    { id: 'when', header: t('crm.followUps.col.when'), cell: (row) => <FollowUpChip iso={row.dueAt} /> },
    {
      id: 'lead',
      header: t('crm.followUps.col.lead'),
      className: 'min-w-48',
      cell: (row) => (
        <div className="min-w-0">
          <Link to={paths.crm.leadDetail(row.leadId)} className="font-semibold hover:underline">
            {row.leadName}
          </Link>
          <p className="text-xs text-muted-foreground">{interestText(t, row.interest)}</p>
        </div>
      ),
    },
    { id: 'kind', header: t('crm.followUps.col.type'), cell: (row) => t(`crm.kind.${row.kind}`) },
    { id: 'note', header: t('crm.followUps.col.note'), className: 'min-w-56', cell: (row) => row.note || <span aria-hidden="true">–</span> },
    {
      id: 'actions',
      header: t('crm.followUps.col.actions'),
      hideHeader: true,
      cell: (row) => (
        <div className="flex flex-wrap gap-2">
          <Button asChild variant="secondary" size="sm">
            <Link to={`${paths.crm.leadDetail(row.leadId)}?tab=call`}>{t('crm.followUps.callNow')}</Link>
          </Button>
          {canWhatsApp ? (
            <Button asChild variant="secondary" size="sm">
              <Link to={`${paths.crm.leadDetail(row.leadId)}?tab=whatsapp`}>{t('crm.detail.whatsapp')}</Link>
            </Button>
          ) : null}
          {canEdit ? (
            <Button variant="ghost" size="sm" onClick={() => markDone(row)} disabled={complete.isPending}>
              <Check aria-hidden="true" />
              {t('crm.detail.markDone')}
            </Button>
          ) : null}
        </div>
      ),
    },
  ];

  return (
    <div className="space-y-4">
      <PageHeader
        title={t('nav.followUps')}
        description={t('crm.followUps.weekOf', { from: formatDate(weekStart), to: formatDate(addDays(weekStart, 6)), showing })}
        actions={
          canEdit ? (
            <Button asChild>
              <Link to={paths.crm.leads}>
                <Plus aria-hidden="true" />
                {t('crm.followUps.schedule')}
              </Link>
            </Button>
          ) : null
        }
      />

      <div className="max-w-xs space-y-1.5">
        <Label htmlFor="followups-counsellor">{t('crm.leads.counsellor')}</Label>
        <Select id="followups-counsellor" value={counsellorId === '' ? 'all' : counsellorId} onChange={(event) => change({ counsellor: event.target.value })} disabled={counsellors.isPending}>
          <option value="all">{t('crm.leads.allCounsellors')}</option>
          {(counsellors.data ?? []).map((person) => (
            <option key={person.id} value={person.id}>
              {person.id === user?.id ? t('crm.followUps.me') : person.name}
            </option>
          ))}
        </Select>
      </div>

      <QueryState query={board} skeleton={<BoardSkeleton />}>
        {(data) => (
          <div className={cn('space-y-4 transition-opacity', board.isPlaceholderData && 'opacity-60')}>
            <div className="grid gap-3 sm:grid-cols-3">
              <StatCard label={t('crm.followUps.overdue')} value={formatNumber(data.counts.overdue)} hint={t('crm.followUps.overdueHint')} tone={data.counts.overdue > 0 ? 'danger' : 'default'} icon={<AlertCircle />} />
              <StatCard label={t('crm.followUps.dueToday')} value={formatNumber(data.counts.dueToday)} hint={t('crm.followUps.dueTodayHint')} icon={<Clock />} />
              <StatCard label={t('crm.followUps.thisWeek')} value={formatNumber(data.counts.thisWeek)} hint={t('crm.followUps.thisWeekHint')} icon={<CalendarClock />} />
            </div>

            <Card className="space-y-3 p-4" aria-labelledby="week-title">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h2 id="week-title" className="text-base font-bold">
                  {weekStart === thisMonday ? t('crm.followUps.weekTitle') : t('crm.followUps.weekTitleOther', { from: formatDay(weekStart) })}
                </h2>
                <div className="flex items-center gap-2">
                  {weekStart !== thisMonday ? (
                    <Button variant="ghost" size="sm" onClick={() => change({ week: thisMonday })}>
                      {t('crm.followUps.backToThisWeek')}
                    </Button>
                  ) : null}
                  <Button variant="secondary" size="icon" aria-label={t('crm.followUps.previousWeek')} onClick={() => change({ week: addDays(weekStart, -7) })}>
                    <ChevronLeft aria-hidden="true" />
                  </Button>
                  <Button variant="secondary" size="icon" aria-label={t('crm.followUps.nextWeek')} onClick={() => change({ week: addDays(weekStart, 7) })}>
                    <ChevronRight aria-hidden="true" />
                  </Button>
                </div>
              </div>
              <WeekGrid board={data} today={today} />
            </Card>

            <section aria-labelledby="attention-title" className="space-y-2">
              <h2 id="attention-title" className="text-base font-bold">
                {t('crm.followUps.attentionTitle')}
              </h2>
              <DataTable<FollowUp>
                caption={t('crm.followUps.caption')}
                columns={columns}
                rows={data.attention}
                getRowId={(row) => row.id}
                minWidth={820}
                emptyTitle={t('crm.followUps.emptyTitle')}
                emptyDescription={t('crm.followUps.emptyText')}
                rowClassName={(row) => (istDay(row.dueAt) < today ? 'bg-destructive-soft/40' : undefined)}
              />
            </section>
          </div>
        )}
      </QueryState>
    </div>
  );
}
