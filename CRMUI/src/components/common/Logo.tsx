import { Link } from 'react-router-dom';
import { cn } from '@/lib/cn';

export interface LogoProps {
  to?: string;
  /** Hide the word and show only the square mark. */
  markOnly?: boolean;
  className?: string;
}

/** Placeholder brand mark. Replace the "P" with the institute's logo when it is ready. */
export function Logo({ to = '/', markOnly = false, className }: LogoProps) {
  return (
    <Link to={to} className={cn('inline-flex min-h-11 items-center gap-2.5 rounded-xl', className)} aria-label="Pariksha home">
      <span aria-hidden="true" className="flex size-8 items-center justify-center rounded-[9px] bg-primary text-base font-bold text-primary-foreground">
        P
      </span>
      {markOnly ? null : <span className="text-[17px] font-bold">Pariksha</span>}
    </Link>
  );
}
