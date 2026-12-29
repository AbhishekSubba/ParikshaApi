import { useTranslation } from 'react-i18next';
import { cn } from '@/lib/cn';
import type { QuestionType } from '@/types';
import { questionTypes } from '../lib/filters';

export interface TypeCardsProps {
  value: QuestionType;
  onChange: (type: QuestionType) => void;
  disabled?: boolean;
}

/** The four kinds of question, as big buttons. The chosen one is filled and has a check, so colour is not the only signal. */
export function TypeCards({ value, onChange, disabled = false }: TypeCardsProps) {
  const { t } = useTranslation();

  return (
    <fieldset className="space-y-2" disabled={disabled}>
      <legend className="text-sm font-semibold">{t('admin.editor.typeLegend')}</legend>
      <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
        {questionTypes.map((type) => (
          <label
            key={type}
            className={cn(
              'flex min-h-11 cursor-pointer items-center justify-center gap-2 rounded-xl border-2 px-3 py-2 text-center text-sm font-semibold transition-colors',
              'has-[:focus-visible]:outline has-[:focus-visible]:outline-[3px] has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-[rgb(var(--ring))]',
              value === type ? 'border-primary bg-primary text-primary-foreground' : 'border-input bg-card hover:bg-muted',
              disabled && 'cursor-not-allowed opacity-60',
            )}
          >
            <input type="radio" name="question-type" value={type} checked={value === type} onChange={() => onChange(type)} className="sr-only" />
            <span aria-hidden="true">{value === type ? '✓ ' : ''}</span>
            {t(`exam.questionType.${type}`)}
          </label>
        ))}
      </div>
      <p className="text-xs text-muted-foreground">{t(`admin.editor.typeHelp.${value}`)}</p>
    </fieldset>
  );
}
