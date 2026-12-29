import { cn } from '@/lib/cn';
import { initials } from '@/lib/format';

export interface AvatarProps {
  name: string;
  className?: string;
}

/** A circle with the person's initials. The name is read out by the text next to it, so this is decorative. */
export function Avatar({ name, className }: AvatarProps) {
  return (
    <span
      aria-hidden="true"
      className={cn('inline-flex size-10 shrink-0 items-center justify-center rounded-full bg-primary-soft text-sm font-bold text-primary-text', className)}
    >
      {initials(name)}
    </span>
  );
}
