import { AlertTriangle } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';

export interface TabSwitchWarningProps {
  open: boolean;
  /** How many times the student has left the page, including this time. */
  count: number;
  /** The test submits itself at this many warnings. 0 means there is no limit. */
  limit: number;
  onClose: () => void;
}

/** Shown when the student comes back after leaving the test page. It says how many warnings are left. */
export function TabSwitchWarning({ open, count, limit, onClose }: TabSwitchWarningProps) {
  const { t } = useTranslation();
  const lastWarning = limit > 0 && count >= limit - 1;

  return (
    <Dialog open={open} onOpenChange={(next) => (next ? undefined : onClose())}>
      <DialogContent hideClose role="alertdialog">
        <DialogHeader>
          <span aria-hidden="true" className="mb-1 flex size-11 items-center justify-center rounded-full bg-warning-soft text-warning-text">
            <AlertTriangle className="size-6" />
          </span>
          <DialogTitle>{t('exam.tabSwitch.title')}</DialogTitle>
          <DialogDescription>
            {limit === 0
              ? t('exam.tabSwitch.noLimit', { count })
              : lastWarning
                ? t('exam.tabSwitch.last', { count, limit })
                : t('exam.tabSwitch.withLimit', { count, limit })}
          </DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button size="lg" onClick={onClose}>
            {t('exam.tabSwitch.back')}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
