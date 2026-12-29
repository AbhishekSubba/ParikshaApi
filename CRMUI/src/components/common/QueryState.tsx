import type { ReactNode } from 'react';
import type { UseQueryResult } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { ErrorState } from './ErrorState';

export interface QueryStateProps<T> {
  query: UseQueryResult<T>;
  /** Shown while the first load is running. Match the shape of the real content. */
  skeleton: ReactNode;
  /** Return true when the loaded data counts as empty. Then `empty` is shown. */
  isEmpty?: (data: T) => boolean;
  empty?: ReactNode;
  children: (data: T) => ReactNode;
}

/**
 * One place that decides which of the four states a screen is in:
 * loading, error, empty or content. Every data screen uses it so none of them forget a state.
 */
export function QueryState<T>({ query, skeleton, isEmpty, empty, children }: QueryStateProps<T>) {
  const { t } = useTranslation();

  if (query.isPending) {
    return (
      <div role="status" aria-label={t('common.loading')}>
        {skeleton}
      </div>
    );
  }

  if (query.isError) {
    return <ErrorState error={query.error} onRetry={() => void query.refetch()} />;
  }

  if (isEmpty?.(query.data) && empty) {
    return <>{empty}</>;
  }

  return <>{children(query.data)}</>;
}
