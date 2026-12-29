import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Label } from '@/components/ui/label';
import { isTranslationKey } from '../lib/message';

export interface FieldControlProps {
  id: string;
  invalid: boolean;
  'aria-describedby': string | undefined;
}

export interface FieldProps {
  id: string;
  label: string;
  /** A translation key or a sentence from the server. */
  error?: string | undefined;
  hint?: string;
  className?: string;
  /** Receives what the control needs: its id, whether it is invalid, and which text describes it. */
  children: (control: FieldControlProps) => ReactNode;
}

/** A label, a control and the message under it, wired together for screen readers. */
export function Field({ id, label, error, hint, className, children }: FieldProps) {
  const { t } = useTranslation();
  const errorId = `${id}-error`;
  const hintId = `${id}-hint`;
  const describedBy = error ? errorId : hint ? hintId : undefined;

  return (
    <div className={className ?? 'space-y-1.5'}>
      <Label htmlFor={id}>{label}</Label>
      {children({ id, invalid: Boolean(error), 'aria-describedby': describedBy })}
      {error ? (
        <p id={errorId} role="alert" className="text-sm font-semibold text-destructive-text">
          {isTranslationKey(error) ? t(error) : error}
        </p>
      ) : hint ? (
        <p id={hintId} className="text-xs text-muted-foreground">
          {hint}
        </p>
      ) : null}
    </div>
  );
}
