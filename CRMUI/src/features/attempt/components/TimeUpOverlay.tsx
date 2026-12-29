import { Loader2 } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import type { SubmitReason } from '@/types';
import type { SubmitPhase } from './SubmitDialog';

export interface TimeUpOverlayProps {
  /** Why the test is being sent. The student's own choice never shows this dialog. Null keeps it closed. */
  reason: Exclude<SubmitReason, 'student'> | null;
  phase: SubmitPhase;
  error?: string;
  onRetry: () => void;
}

/** When the timer ends or the warning limit is reached. It cannot be closed: the test is being sent. */
export function TimeUpOverlay({ reason, phase, error, onRetry }: TimeUpOverlayProps) {
  const { t } = useTranslation();
  const limit = reason === 'tab-limit';

  return (
    <Dialog open={reason !== null}>
      <DialogContent hideClose role="alertdialog" onEscapeKeyDown={(event) => event.preventDefault()} onInteractOutside={(event) => event.preventDefault()}>
        <DialogHeader>
          <DialogTitle>{limit ? t('exam.tabSwitch.limitTitle') : t('exam.timeUp.title')}</DialogTitle>
          <DialogDescription>
            {phase === 'failed'
              ? (error ?? t('exam.submit.failed'))
              : phase === 'waiting'
                ? t('exam.submit.waiting')
                : limit
                  ? t('exam.tabSwitch.limitText')
                  : t('exam.timeUp.submitting')}
          </DialogDescription>
        </DialogHeader>
        {phase === 'failed' ? (
          <Button size="lg" onClick={onRetry}>
            {t('common.retry')}
          </Button>
        ) : (
          <Loader2 className="mx-auto size-6 animate-spin text-muted-foreground" aria-hidden="true" />
        )}
      </DialogContent>
    </Dialog>
  );
}
