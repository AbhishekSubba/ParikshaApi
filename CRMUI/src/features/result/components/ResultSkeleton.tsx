import { Skeleton } from '@/components/ui/skeleton';

/** The shape of the result page while it loads: a title, five numbers, then the cards. */
export function ResultSkeleton() {
  return (
    <div aria-hidden="true" className="space-y-6">
      <div className="space-y-3">
        <Skeleton className="h-5 w-48" />
        <Skeleton className="h-8 w-72 max-w-full" />
        <Skeleton className="h-4 w-96 max-w-full" />
      </div>
      <Skeleton className="h-12 w-full rounded-xl" />
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-5">
        <Skeleton className="col-span-2 h-28 rounded-2xl lg:col-span-1" />
        {[0, 1, 2, 3].map((index) => (
          <Skeleton key={index} className="h-28 rounded-2xl" />
        ))}
      </div>
      <Skeleton className="h-14 rounded-2xl" />
      <Skeleton className="h-64 rounded-2xl" />
      <Skeleton className="h-52 rounded-2xl" />
    </div>
  );
}
