import { Skeleton } from '@/components/ui/skeleton';

/** Same height and rhythm as SeriesCard, so the page does not jump when data arrives. */
export function SeriesCardSkeleton() {
  return (
    <div aria-hidden="true" className="flex h-full flex-col gap-2.5 rounded-2xl border bg-card p-4 sm:p-5">
      <div className="flex items-center justify-between">
        <Skeleton className="h-5 w-14 rounded-full" />
        <Skeleton className="h-3 w-12" />
      </div>
      <Skeleton className="h-6 w-4/5" />
      <Skeleton className="h-4 w-3/5" />
      <Skeleton className="h-3 w-2/5" />
      <Skeleton className="mt-1 h-8 w-1/2" />
      <div className="mt-auto flex gap-2 pt-2">
        <Skeleton className="h-11 flex-1" />
        <Skeleton className="h-11 w-28" />
      </div>
    </div>
  );
}
