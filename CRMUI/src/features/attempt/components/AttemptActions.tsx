import { ChevronLeft, LayoutGrid } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Button } from '@/components/ui/button';

export interface AttemptActionsProps {
  canPrevious: boolean;
  isLast: boolean;
  /** 1-based position and total, for the palette button on phones. */
  position: number;
  total: number;
  onPrevious: () => void;
  onClear: () => void;
  onMarkNext: () => void;
  onSaveNext: () => void;
  /** Set on phones, where the palette opens from a button. Leave out on large screens, where it is always visible. */
  onOpenPalette?: () => void;
}

/** The two rows of buttons under every question. The big blue button always moves forward. */
export function AttemptActions({ canPrevious, isLast, position, total, onPrevious, onClear, onMarkNext, onSaveNext, onOpenPalette }: AttemptActionsProps) {
  const { t } = useTranslation();

  return (
    <div className="shrink-0 space-y-2 border-t bg-card px-3 pb-[max(0.75rem,env(safe-area-inset-bottom))] pt-2.5">
      <div className="flex gap-2">
        <Button variant="secondary" className="flex-1" onClick={onPrevious} disabled={!canPrevious}>
          <ChevronLeft aria-hidden="true" />
          {t('common.previous')}
        </Button>
        <Button variant="secondary" className="flex-1" onClick={onClear}>
          {t('exam.attempt.clear')}
        </Button>
        {onOpenPalette ? (
          <Button
            variant="secondary"
            className="tabular border-primary bg-primary-soft text-primary-text hover:bg-primary-soft"
            onClick={onOpenPalette}
            aria-label={t('exam.attempt.openPalette', { number: position, total })}
          >
            <LayoutGrid aria-hidden="true" />
            {position}/{total}
          </Button>
        ) : null}
      </div>
      <div className="flex gap-2">
        <Button variant="secondary" size="lg" className="flex-1 whitespace-normal border-2 border-marked px-2 text-[13px] leading-tight text-marked-text" onClick={onMarkNext}>
          {t('exam.attempt.markNext')}
        </Button>
        <Button size="lg" className="flex-1" onClick={onSaveNext}>
          {isLast ? t('exam.attempt.review') : t('exam.attempt.saveNext')}
        </Button>
      </div>
    </div>
  );
}
