import { Loader2, WifiOff } from 'lucide-react';
import { Trans, useTranslation } from 'react-i18next';
import { PaletteDot } from '@/components/exam/PaletteDot';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { useSecondsLeft } from '@/hooks/useSecondsLeft';
import { formatClock } from '@/lib/format';
import type { PaletteStatus } from '@/types';
import { answeredCount, type StatusCounts } from '../state/attemptReducer';

/** confirm: asking. submitting: sending. waiting: no network, will send when it returns. failed: the server said no. */
export type SubmitPhase = 'confirm' | 'submitting' | 'waiting' | 'failed';

export interface SubmitDialogProps {
  open: boolean;
  phase: SubmitPhase;
  /** A sentence for the student when the phase is "failed". */
  error?: string;
  counts: StatusCounts;
  total: number;
  deadlineAt: string;
  serverOffsetMs: number;
  /** Answers that only this device has. */
  unsynced: number;
  offline: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

const rows: ReadonlyArray<{ status: PaletteStatus; labelKey: string }> = [
  { status: 'answered', labelKey: 'answered' },
  { status: 'not-answered', labelKey: 'notAnswered' },
  { status: 'marked', labelKey: 'marked' },
  { status: 'not-visited', labelKey: 'notVisited' },
];

/** The last check before ending the test: how many questions are in each state, and how much time is left. */
export function SubmitDialog({ open, phase, error, counts, total, deadlineAt, serverOffsetMs, unsynced, offline, onConfirm, onCancel }: SubmitDialogProps) {
  const { t } = useTranslation();
  const left = useSecondsLeft(deadlineAt, serverOffsetMs, 1000);
  const busy = phase === 'submitting' || phase === 'waiting';
  const value = (status: PaletteStatus): number => (status === 'answered' ? answeredCount(counts) : counts[status]);

  return (
    <Dialog open={open} onOpenChange={(next) => (next || busy ? undefined : onCancel())}>
      <DialogContent hideClose role="alertdialog">
        <DialogHeader>
          <DialogTitle className="text-xl">{t('exam.submit.title')}</DialogTitle>
          <DialogDescription>
            <Trans i18nKey="exam.submit.timeLeft" values={{ time: formatClock(left) }} components={{ time: <strong className="tabular text-foreground" /> }} />
          </DialogDescription>
        </DialogHeader>

        <div className="overflow-hidden rounded-xl border">
          <ul className="divide-y">
            {rows.map((row) => (
              <li key={row.status} className="flex items-center gap-2.5 px-3 py-2.5 text-sm">
                <PaletteDot status={row.status} className="size-[22px]" />
                <span className="flex-1">{t(`exam.submit.rows.${row.labelKey}`)}</span>
                <span className="tabular font-bold">{value(row.status)}</span>
              </li>
            ))}
          </ul>
          <p className="flex justify-between bg-muted px-3 py-2.5 text-[13px] text-muted-foreground">
            <span>{t('exam.submit.total')}</span>
            <strong className="tabular text-foreground">{total}</strong>
          </p>
        </div>

        {unsynced > 0 || offline ? (
          <p className="flex items-start gap-2 rounded-xl bg-warning-soft px-3 py-2.5 text-[13px] leading-[18px] text-warning-text">
            {offline ? <WifiOff className="mt-0.5 size-4 shrink-0" aria-hidden="true" /> : null}
            <span>{unsynced > 0 ? t('exam.submit.unsynced', { count: unsynced }) : t('exam.submit.offlineNote')}</span>
          </p>
        ) : null}

        {phase === 'waiting' ? (
          <p role="status" className="flex items-start gap-2 text-sm text-muted-foreground">
            <Loader2 className="mt-0.5 size-4 shrink-0 animate-spin" aria-hidden="true" />
            {t('exam.submit.waiting')}
          </p>
        ) : null}
        {phase === 'failed' ? (
          <p role="alert" className="rounded-xl bg-destructive-soft px-3 py-2.5 text-sm text-destructive-text">
            {error ?? t('exam.submit.failed')}
          </p>
        ) : null}

        <DialogFooter className="sm:flex-col sm:justify-stretch">
          <Button size="lg" onClick={onConfirm} loading={phase === 'submitting'} disabled={phase === 'waiting'}>
            {phase === 'failed' ? t('common.retry') : t('exam.submit.confirm')}
          </Button>
          <Button variant="secondary" size="lg" onClick={onCancel} disabled={busy}>
            {t('exam.submit.cancel')}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
