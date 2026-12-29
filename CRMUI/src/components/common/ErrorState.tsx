import { useTranslation } from 'react-i18next';
import { AlertTriangle, RefreshCw } from 'lucide-react';
import { errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/cn';

export interface ErrorStateProps {
  /** The thrown error. Its message is shown when it is an ApiError. */
  error?: unknown;
  title?: string;
  onRetry?: () => void;
  className?: string;
}

export function ErrorState({ error, title, onRetry, className }: ErrorStateProps) {
  const { t } = useTranslation();
  return (
    <div role="alert" className={cn('flex flex-col items-center gap-3 px-4 py-10 text-center', className)}>
      <span aria-hidden="true" className="flex size-12 items-center justify-center rounded-full bg-destructive-soft text-destructive-text">
        <AlertTriangle className="size-6" />
      </span>
      <div className="space-y-1">
        <p className="text-base font-bold">{title ?? t('common.errorTitle')}</p>
        <p className="mx-auto max-w-sm text-sm text-muted-foreground">{error ? errorMessage(error) : t('common.errorMessage')}</p>
      </div>
      {onRetry ? (
        <Button variant="secondary" onClick={onRetry}>
          <RefreshCw aria-hidden="true" />
          {t('common.retry')}
        </Button>
      ) : null}
    </div>
  );
}
