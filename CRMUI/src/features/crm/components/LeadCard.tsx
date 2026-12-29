import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { paths } from '@/app/paths';
import { Badge } from '@/components/ui/badge';
import { KanbanMove, type KanbanCardControls } from '@/components/common/KanbanBoard';
import { cn } from '@/lib/cn';
import { formatINR, initials } from '@/lib/format';
import type { LeadSummary } from '@/types';
import { FollowUpChip } from './FollowUpChip';
import { interestText } from './text';

export interface LeadCardProps {
  lead: LeadSummary;
  controls: KanbanCardControls;
}

/** One lead on the board: who, what they want, how they found us and when to call next. */
export function LeadCard({ lead, controls }: LeadCardProps) {
  const { t } = useTranslation();
  const lost = lead.stage === 'lost';
  return (
    <article className={cn('flex flex-col gap-2 rounded-xl border bg-card p-3 shadow-sm', controls.dragging && 'ring-2 ring-primary')}>
      <div className="flex items-start justify-between gap-2">
        <Link to={paths.crm.leadDetail(lead.id)} draggable={false} className="min-w-0 break-words text-sm font-bold text-foreground hover:underline">
          {lead.name}
        </Link>
        <span className="tabular shrink-0 text-sm font-semibold">{formatINR(lead.payable)}</span>
      </div>
      <p className="text-xs text-muted-foreground">{interestText(t, lead.interest)}</p>
      <div className="flex flex-wrap items-center gap-1.5">
        <Badge tone="primary">{t(`crm.source.${lead.source}`)}</Badge>
        {lost && lead.lostReason ? <Badge tone="destructive">{t(`crm.lostReason.${lead.lostReason}`)}</Badge> : <FollowUpChip iso={lead.nextFollowUpAt} />}
      </div>
      <div className="flex items-center justify-between gap-2 text-xs text-muted-foreground">
        <span className="tabular">{lead.phoneMasked}</span>
        <span className="flex items-center gap-1.5">
          <span aria-hidden="true" className="flex size-6 items-center justify-center rounded-full bg-primary-soft text-[10px] font-bold text-primary-text">
            {initials(lead.counsellorName)}
          </span>
          <span className="sr-only">{t('crm.board.counsellor', { name: lead.counsellorName })}</span>
        </span>
      </div>
      <KanbanMove label={t('crm.board.moveLabel', { name: lead.name })} controls={controls} />
    </article>
  );
}
