import { useId } from 'react';
import { useTranslation } from 'react-i18next';
import { useMediaQuery } from '@/hooks/useMediaQuery';

const DIGIT_KEYS = ['7', '8', '9', '4', '5', '6', '1', '2', '3'] as const;

const keyClass =
  'flex h-11 items-center justify-center rounded-xl border border-input bg-card text-xl font-semibold hover:bg-muted active:bg-muted';
const wideKeyClass = 'flex h-11 items-center justify-center rounded-xl border border-input bg-muted text-sm font-semibold hover:bg-border';

export interface NumericAnswerProps {
  value: string;
  onChange: (text: string) => void;
}

/**
 * The box for a numerical answer. On a phone the system keyboard stays closed and an on-screen keypad
 * (the same one in the design) is used instead, so the question is never covered. On a computer the student types.
 */
export function NumericAnswer({ value, onChange }: NumericAnswerProps) {
  const { t } = useTranslation();
  const inputId = useId();
  const useKeypad = useMediaQuery('(pointer: coarse)');

  const toggleMinus = (): void => onChange(value.startsWith('-') ? value.slice(1) : `-${value}`);

  return (
    <div className="space-y-3">
      <div>
        <label htmlFor={inputId} className="mb-1.5 block text-xs font-semibold text-muted-foreground">
          {t('exam.attempt.yourAnswer')}
        </label>
        <input
          id={inputId}
          type="text"
          inputMode={useKeypad ? 'none' : 'decimal'}
          autoComplete="off"
          spellCheck={false}
          value={value}
          onChange={(event) => onChange(event.target.value)}
          className="tabular h-14 w-full rounded-xl border-2 border-primary bg-card px-4 text-2xl font-semibold text-foreground"
        />
      </div>

      {useKeypad ? (
        <div className="grid grid-cols-3 gap-2">
          {DIGIT_KEYS.map((key) => (
            <button key={key} type="button" className={keyClass} onClick={() => onChange(value + key)}>
              {key}
            </button>
          ))}
          <button type="button" className={keyClass} onClick={toggleMinus} aria-label={t('exam.attempt.keypad.minus')}>
            −
          </button>
          <button type="button" className={keyClass} onClick={() => onChange(`${value}0`)}>
            0
          </button>
          <button type="button" className={keyClass} onClick={() => onChange(`${value}.`)} aria-label={t('exam.attempt.keypad.decimal')}>
            .
          </button>
          <button type="button" className={`${wideKeyClass} col-span-2`} onClick={() => onChange(value.slice(0, -1))}>
            {t('exam.attempt.keypad.backspace')}
          </button>
          <button type="button" className={wideKeyClass} onClick={() => onChange('')}>
            {t('exam.attempt.keypad.clear')}
          </button>
        </div>
      ) : (
        <p className="text-sm text-muted-foreground">{t('exam.attempt.typeAnswer')}</p>
      )}
    </div>
  );
}
