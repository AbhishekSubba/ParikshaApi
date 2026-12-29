import { forwardRef, type InputHTMLAttributes } from 'react';
import { cn } from '@/lib/cn';

export type CheckboxProps = Omit<InputHTMLAttributes<HTMLInputElement>, 'type'>;

/** A native checkbox, 20px, tinted with the primary colour. Always give it a label or aria-label. */
export const Checkbox = forwardRef<HTMLInputElement, CheckboxProps>(function Checkbox({ className, ...props }, ref) {
  return <input ref={ref} type="checkbox" className={cn('size-5 shrink-0 cursor-pointer accent-[rgb(var(--primary))]', className)} {...props} />;
});
