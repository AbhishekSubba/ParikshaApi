import { useTranslation } from 'react-i18next';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import type { InstructionsData } from '../lib/instructionsData';
import { InstructionsBody } from './InstructionsBody';

export interface InstructionsDialogProps {
  open: boolean;
  data: InstructionsData;
  onClose: () => void;
}

/** The same instructions as before the test, opened over the question. The clock keeps running behind it. */
export function InstructionsDialog({ open, data, onClose }: InstructionsDialogProps) {
  const { t } = useTranslation();

  return (
    <Dialog open={open} onOpenChange={(next) => (next ? undefined : onClose())}>
      <DialogContent className="max-w-xl bg-background">
        <DialogHeader>
          <DialogTitle>{t('exam.instructions.dialogTitle')}</DialogTitle>
          <DialogDescription>{t('exam.instructions.dialogNote')}</DialogDescription>
        </DialogHeader>
        <InstructionsBody data={data} />
        <DialogFooter>
          <Button size="lg" onClick={onClose}>
            {t('exam.instructions.backToTest')}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
