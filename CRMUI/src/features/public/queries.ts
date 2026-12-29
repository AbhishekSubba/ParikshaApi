import { useQuery } from '@tanstack/react-query';
import { getSeriesBySlug, listPricingPlans, listPublishedSeries } from '@/api/series.api';
import { isApiError } from '@/api/errors';

export const publicKeys = {
  series: ['public', 'series'] as const,
  seriesDetail: (slug: string) => ['public', 'series', slug] as const,
  plans: ['public', 'pricing-plans'] as const,
};

export function useSeriesList() {
  return useQuery({ queryKey: publicKeys.series, queryFn: listPublishedSeries });
}

export function useSeriesDetail(slug: string | undefined) {
  return useQuery({
    queryKey: publicKeys.seriesDetail(slug ?? ''),
    queryFn: () => getSeriesBySlug(slug ?? ''),
    enabled: Boolean(slug),
    // A missing series will not appear on a second try, so do not wait for one.
    retry: (failureCount, error) => !(isApiError(error) && error.status === 404) && failureCount < 1,
  });
}

export function usePricingPlans() {
  return useQuery({ queryKey: publicKeys.plans, queryFn: listPricingPlans });
}
