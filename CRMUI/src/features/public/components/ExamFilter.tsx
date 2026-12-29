import { useTranslation } from 'react-i18next';
import { examFamilies } from '@/config/exams';
import { cn } from '@/lib/cn';
import type { ExamFamily } from '@/types';

export interface ExamFilterProps {
  /** The selected exam group, or null for all. */
  value: ExamFamily | null;
  onChange: (value: ExamFamily | null) => void;
}

const chipBase = 'inline-flex min-h-11 items-center rounded-full border px-4 text-sm transition-colors hover:bg-muted';
const chipOn = 'border-2 border-primary bg-primary-soft font-bold text-primary-text';
const chipOff = 'border-input bg-card font-medium text-foreground';

/** Filter chips. The chosen one is bold and has a thicker border, so colour is not the only signal. */
export function ExamFilter({ value, onChange }: ExamFilterProps) {
  const { t } = useTranslation();

  return (
    <div role="group" aria-label={t('public.series.filterLabel')} className="flex flex-wrap gap-2">
      <button type="button" aria-pressed={value === null} onClick={() => onChange(null)} className={cn(chipBase, value === null ? chipOn : chipOff)}>
        {t('exam.all')}
      </button>
      {examFamilies.map((family) => (
        <button
          key={family}
          type="button"
          aria-pressed={value === family}
          onClick={() => onChange(family)}
          className={cn(chipBase, value === family ? chipOn : chipOff)}
        >
          {t(`exam.family.${family}`)}
        </button>
      ))}
    </div>
  );
}
