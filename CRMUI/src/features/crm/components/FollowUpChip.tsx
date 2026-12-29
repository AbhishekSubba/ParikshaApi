import { useTranslation } from 'react-i18next';
import { AlertCircle, CalendarClock, Clock } from 'lucide-react';
import { Badge } from '@/components/ui/badge';
import type { IsoDateTime } from '@/types';
import { followUpWhen, whenTone } from '../lib/followUpWhen';
import { whenText } from './text';

export interface FollowUpChipProps {
  /** When the next follow-up is due, or null when none is planned. */
  iso: IsoDateTime | null;
  className?: string;
}

/** The follow-up date on a card or a row. Late and today get a symbol as well as a colour. */
export function FollowUpChip({ iso, className }: FollowUpChipProps) {
  const { t } = useTranslation();
  const when = followUpWhen(iso);
  const tone = whenTone(when);
  const Icon = when.kind === 'late' ? AlertCircle : when.kind === 'today' ? Clock : CalendarClock;
  return (
    <Badge tone={tone} {...(className ? { className } : {})}>
      {when.kind === 'none' ? null : <Icon className="size-3" aria-hidden="true" />}
      {whenText(t, when)}
    </Badge>
  );
}
