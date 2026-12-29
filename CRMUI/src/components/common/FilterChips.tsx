import { cn } from '@/lib/cn';

export interface FilterOption<V extends string> {
  value: V;
  label: string;
}

export interface FilterChipsProps<V extends string> {
  /** Read out before the chips, for example "Filter by subject". */
  label: string;
  options: FilterOption<V>[];
  value: V;
  onChange: (value: V) => void;
  className?: string;
}

const chipBase = 'inline-flex min-h-11 items-center rounded-full border px-4 text-sm transition-colors hover:bg-muted';
const chipOn = 'border-2 border-primary bg-primary-soft font-bold text-primary-text';
const chipOff = 'border-input bg-card font-medium text-foreground';

/** A row of pill buttons where exactly one is chosen. The chosen one is bold with a thicker border, so colour is not the only signal. */
export function FilterChips<V extends string>({ label, options, value, onChange, className }: FilterChipsProps<V>) {
  return (
    <div role="group" aria-label={label} className={cn('flex flex-wrap gap-2', className)}>
      {options.map((option) => (
        <button
          key={option.value}
          type="button"
          aria-pressed={value === option.value}
          onClick={() => onChange(option.value)}
          className={cn(chipBase, value === option.value ? chipOn : chipOff)}
        >
          {option.label}
        </button>
      ))}
    </div>
  );
}
