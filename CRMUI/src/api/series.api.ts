import { env } from '@/config/env';
import { applyToPublicDetail, publicDetailForCreated, publicSeriesList } from '@/mocks/admin/seriesStore';
import { pricingPlans } from '@/mocks/pricing';
import { seriesDetails } from '@/mocks/series';
import type { PricingPlan, TestSeries, TestSeriesDetail } from '@/types';
import { ApiError } from './errors';
import { http } from './http';
import { simulate } from './mock';

/**
 * Published test series for the public pages. The screen filters by exam on its own,
 * so a student switching the filter sees the result at once.
 *
 * .NET: GET /api/v1/series
 *   200: TestSeries[]   (only status "published")
 */
export async function listPublishedSeries(): Promise<TestSeries[]> {
  if (!env.useMockApi) {
    return http.get<TestSeries[]>('/series');
  }
  // Prices and status follow what the admin has set on the pricing screen.
  return simulate(() => publicSeriesList());
}

/**
 * One series with its test list, found by the slug in the public URL.
 *
 * .NET: GET /api/v1/series/{slug}
 *   200: TestSeriesDetail
 *   404: { code: "SERIES_NOT_FOUND" }
 */
export async function getSeriesBySlug(slug: string): Promise<TestSeriesDetail> {
  if (!env.useMockApi) {
    return http.get<TestSeriesDetail>(`/series/${encodeURIComponent(slug)}`);
  }

  return simulate(() => {
    const base = seriesDetails.find((series) => series.slug === slug);
    const found = base ? applyToPublicDetail(base) : publicDetailForCreated(slug);
    if (!found) {
      throw new ApiError(404, { code: 'SERIES_NOT_FOUND', message: 'We could not find this test series. It may have been removed.' });
    }
    return found;
  });
}

/**
 * The plans on the pricing page.
 *
 * .NET: GET /api/v1/pricing-plans
 *   200: PricingPlan[]
 */
export async function listPricingPlans(): Promise<PricingPlan[]> {
  if (!env.useMockApi) {
    return http.get<PricingPlan[]>('/pricing-plans');
  }
  return simulate(() => pricingPlans);
}
