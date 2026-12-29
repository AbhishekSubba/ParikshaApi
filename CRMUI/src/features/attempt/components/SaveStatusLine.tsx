import { AlertTriangle, CheckCircle2, Loader2, WifiOff } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { cn } from '@/lib/cn';
import { formatTime } from '@/lib/format';
import type { SaveStatus } from '../hooks/useAutosave';

const view = {
  saved: { Icon: CheckCircle2, tone: 'text-success-text', spin: false },
  saving: { Icon: Loader2, tone: 'text-muted-foreground', spin: true },
  offline: { Icon: WifiOff, tone: 'text-warning-text', spin: false },
  error: { Icon: AlertTriangle, tone: 'text-destructive-text', spin: false },
} as const satisfies Record<SaveStatus, { Icon: typeof CheckCircle2; tone: string; spin: boolean }>;

export interface SaveStatusLineProps {
  status: SaveStatus;
  lastSavedAt: string | null;
  /** The text on the right, for example "Q14 · Single answer · +4 · −1". */
  meta: string;
}

/** One line under the section tabs: whether the answers are safe, and which question this is. */
export function SaveStatusLine({ status, lastSavedAt, meta }: SaveStatusLineProps) {
  const { t } = useTranslation();
  const { Icon, tone, spin } = view[status];

  const text =
    status === 'saved'
      ? lastSavedAt
        ? t('exam.attempt.saved', { time: formatTime(lastSavedAt) })
        : t('exam.attempt.savedShort')
      : t(`exam.attempt.${status}`);

  return (
    <div className="flex h-8 shrink-0 items-center justify-between gap-3 px-3 text-xs">
      <span className={cn('flex items-center gap-1.5 font-medium', tone)}>
        <Icon className={cn('size-3.5', spin && 'animate-spin')} aria-hidden="true" />
        {text}
      </span>
      <span className="tabular truncate text-muted-foreground">{meta}</span>
    </div>
  );
}
