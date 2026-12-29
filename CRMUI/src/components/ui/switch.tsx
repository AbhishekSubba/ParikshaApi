import type { ButtonHTMLAttributes } from 'react';
import { cn } from '@/lib/cn';

export interface SwitchProps extends Omit<ButtonHTMLAttributes<HTMLButtonElement>, 'onChange' | 'role'> {
  checked: boolean;
  onCheckedChange: (checked: boolean) => void;
  /** Show the words "On" and "Off" next to the switch, so the state is never colour only. */
  showState?: boolean;
}

export function Switch({ checked, onCheckedChange, showState = true, className, disabled, ...props }: SwitchProps) {
  return (
    <span className="inline-flex items-center gap-2">
      {showState ? <span className="w-7 text-xs font-bold text-muted-foreground">{checked ? 'On' : 'Off'}</span> : null}
      <button
        type="button"
        role="switch"
        aria-checked={checked}
        disabled={disabled}
        onClick={() => onCheckedChange(!checked)}
        className={cn(
          'relative inline-flex h-7 w-12 shrink-0 items-center rounded-full border-2 transition-colors disabled:cursor-not-allowed disabled:opacity-50',
          checked ? 'border-primary bg-primary' : 'border-input bg-card',
          className,
        )}
        {...props}
      >
        <span
          aria-hidden="true"
          className={cn('absolute size-[18px] rounded-full transition-all', checked ? 'left-[22px] bg-white' : 'left-0.5 bg-input')}
        />
      </button>
    </span>
  );
}
