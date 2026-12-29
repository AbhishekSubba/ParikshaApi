import type { ReactNode } from 'react';
import { Card } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { cn } from '@/lib/cn';

export interface StatCardProps {
  label: string;
  /** The big number, already formatted, for example "₹6,84,300". */
  value: string;
  /** One short line under the number, for example "312 joined this month". */
  hint?: string;
  icon?: ReactNode;
  /** Colours the number. Use "danger" only together with words in the hint, never alone. */
  tone?: 'default' | 'success' | 'danger';
  isLoading?: boolean;
  className?: string;
}

const toneClass: Record<NonNullable<StatCardProps['tone']>, string> = {
  default: 'text-foreground',
  success: 'text-success-text',
  danger: 'text-destructive-text',
};

export function StatCard({ label, value, hint, icon, tone = 'default', isLoading = false, className }: StatCardProps) {
  return (
    <Card className={cn('p-4', className)}>
      <div className="flex items-start justify-between gap-2">
        <p className="text-sm text-muted-foreground">{label}</p>
        {icon ? (
          <span aria-hidden="true" className="flex size-8 items-center justify-center rounded-lg bg-primary-soft text-primary-text [&_svg]:size-4">
            {icon}
          </span>
        ) : null}
      </div>
      {isLoading ? (
        <div className="mt-2 space-y-2" role="status" aria-label={`Loading ${label}`}>
          <Skeleton className="h-8 w-28" />
          <Skeleton className="h-3 w-36" />
        </div>
      ) : (
        <>
          <p className={cn('tabular mt-1 text-[28px] font-bold leading-9', toneClass[tone])}>{value}</p>
          {hint ? <p className="mt-0.5 text-xs text-muted-foreground">{hint}</p> : null}
        </>
      )}
    </Card>
  );
}
