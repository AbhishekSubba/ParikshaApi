import type { ReactNode } from 'react';
import type { TFunction } from 'i18next';
import { useTranslation } from 'react-i18next';
import { ArrowRight, CalendarCheck, CalendarPlus, MessageCircle, Phone, Receipt, StickyNote, UserPlus } from 'lucide-react';
import { EmptyState } from '@/components/common/EmptyState';
import { QueryState } from '@/components/common/QueryState';
import { Skeleton } from '@/components/ui/skeleton';
import { formatDateTime, formatINR } from '@/lib/format';
import type { LeadEvent, LeadEventCode } from '@/types';
import { useLeadEvents } from '../queries';

const icons: Record<LeadEventCode, ReactNode> = {
  created: <UserPlus />,
  'stage-changed': <ArrowRight />,
  note: <StickyNote />,
  call: <Phone />,
  'whatsapp-sent': <MessageCircle />,
  'quote-updated': <Receipt />,
  'follow-up-scheduled': <CalendarPlus />,
  'follow-up-done': <CalendarCheck />,
};

function text(value: string | number | undefined): string {
  return value === undefined ? '' : String(value);
}

/** The line in bold. It is written here from the code, so it follows the reader's language. */
function titleOf(t: TFunction, event: LeadEvent): string {
  const p = event.params;
  switch (event.code) {
    case 'created':
      return p.referredBy
        ? t('crm.event.createdReferral', { source: t(`crm.source.${text(p.source)}`), name: text(p.referredBy) })
        : t('crm.event.created', { source: t(`crm.source.${text(p.source)}`) });
    case 'stage-changed':
      return p.to === 'lost' && p.reason
        ? t('crm.event.lost', { from: t(`crm.stage.${text(p.from)}`), reason: t(`crm.lostReason.${text(p.reason)}`) })
        : t('crm.event.stage', { from: t(`crm.stage.${text(p.from)}`), to: t(`crm.stage.${text(p.to)}`) });
    case 'note':
      return t('crm.event.note');
    case 'call':
      return t('crm.event.call', { outcome: t(`crm.callOutcome.${text(p.outcome)}`), minutes: Number(p.minutes ?? 0) });
    case 'whatsapp-sent':
      return t('crm.event.whatsapp', { template: text(p.template) });
    case 'quote-updated':
      return t('crm.event.quote', { payable: formatINR(Number(p.payable ?? 0)) });
    case 'follow-up-scheduled':
      return t('crm.event.followUpScheduled', { kind: t(`crm.kind.${text(p.kind)}`), when: p.at ? formatDateTime(text(p.at)) : '' });
    case 'follow-up-done':
      return t('crm.event.followUpDone', { kind: t(`crm.kind.${text(p.kind)}`) });
  }
}

function TimelineSkeleton() {
  return (
    <ul className="space-y-4">
      {[0, 1, 2, 3].map((row) => (
        <li key={row} className="flex gap-3">
          <Skeleton className="size-9 rounded-full" />
          <div className="flex-1 space-y-2">
            <Skeleton className="h-4 w-2/3" />
            <Skeleton className="h-3 w-1/3" />
          </div>
        </li>
      ))}
    </ul>
  );
}

/** Everything that has happened with this lead, newest first. */
export function LeadTimeline({ leadId }: { leadId: string }) {
  const { t } = useTranslation();
  const events = useLeadEvents(leadId);
  return (
    <QueryState
      query={events}
      skeleton={<TimelineSkeleton />}
      isEmpty={(list) => list.length === 0}
      empty={<EmptyState title={t('crm.timeline.emptyTitle')} description={t('crm.timeline.emptyText')} className="py-6" />}
    >
      {(list) => (
        <ol className="space-y-4">
          {list.map((event) => (
            <li key={event.id} className="flex gap-3">
              <span aria-hidden="true" className="flex size-9 shrink-0 items-center justify-center rounded-full bg-primary-soft text-primary-text [&_svg]:size-4">
                {icons[event.code]}
              </span>
              <div className="min-w-0 flex-1">
                <p className="text-sm font-semibold">{titleOf(t, event)}</p>
                {event.text ? <p className="mt-0.5 whitespace-pre-line break-words text-sm text-muted-foreground">{event.text}</p> : null}
                <p className="mt-0.5 text-xs text-muted-foreground">{t('crm.timeline.by', { name: event.byName, when: formatDateTime(event.at) })}</p>
              </div>
            </li>
          ))}
        </ol>
      )}
    </QueryState>
  );
}
