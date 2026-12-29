import { useTranslation } from 'react-i18next';
import { Check } from 'lucide-react';
import { cn } from '@/lib/cn';

export type ImportStep = 'upload' | 'review' | 'done';

const steps: ImportStep[] = ['upload', 'review', 'done'];

/** The three steps in a row. The current one is marked for screen readers, and finished ones have a check. */
export function ImportSteps({ current }: { current: ImportStep }) {
  const { t } = useTranslation();
  const currentIndex = steps.indexOf(current);

  return (
    <ol aria-label={t('admin.import.stepsLabel')} className="flex flex-wrap items-center gap-x-3 gap-y-2">
      {steps.map((step, index) => {
        const finished = index < currentIndex;
        const active = index === currentIndex;
        return (
          <li key={step} aria-current={active ? 'step' : undefined} className="flex items-center gap-2">
            <span
              aria-hidden="true"
              className={cn(
                'flex size-7 items-center justify-center rounded-full text-xs font-bold',
                finished ? 'bg-success text-white' : active ? 'bg-primary text-primary-foreground' : 'border border-input bg-card text-muted-foreground',
              )}
            >
              {finished ? <Check className="size-4" /> : index + 1}
            </span>
            <span className={cn('text-sm', active ? 'font-bold' : 'font-medium text-muted-foreground')}>
              <span className="sr-only">{t('admin.import.stepWord', { number: index + 1 })}: </span>
              {t(`admin.import.step.${step}`)}
              {finished ? <span className="sr-only"> ({t('admin.import.stepDone')})</span> : null}
            </span>
            {index < steps.length - 1 ? <span aria-hidden="true" className="ml-1 hidden h-px w-8 bg-border sm:block" /> : null}
          </li>
        );
      })}
    </ol>
  );
}
