import { env } from '@/config/env';
import { createCoupon as addCoupon, createSeries as addSeries, listAdminSeries, updatePricing as changePricing, updateSeries as changeSeries } from '@/mocks/admin/seriesStore';
import type { AdminSeries, AdminSeriesList, CreateCouponRequest, CreateSeriesRequest, UpdatePricingRequest, UpdateSeriesRequest } from '@/types';
import { requireAdmin } from './adminGuard';
import { http } from './http';
import { simulate } from './mock';

/**
 * Every series with its price, enrolments and coupons.
 *
 * .NET: GET /api/v1/admin/series
 *   200: AdminSeriesList
 */
export async function getAdminSeries(): Promise<AdminSeriesList> {
  if (!env.useMockApi) return http.get<AdminSeriesList>('/admin/series');
  return simulate(() => {
    requireAdmin();
    return listAdminSeries();
  });
}

/**
 * Starts a new series as a draft. Students cannot see it until it is published.
 *
 * .NET: POST /api/v1/admin/series
 *   body:    CreateSeriesRequest
 *   201:     AdminSeries
 *   422:     { code: "VALIDATION_FAILED", details: { name: [...], price: [...] } }
 */
export async function createSeries(request: CreateSeriesRequest): Promise<AdminSeries> {
  if (!env.useMockApi) return http.post<AdminSeries>('/admin/series', request);
  return simulate(
    () => {
      requireAdmin();
      return addSeries(request);
    },
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Changes the name, the tagline or whether the series is published.
 *
 * .NET: PUT /api/v1/admin/series/{id}
 *   body:    UpdateSeriesRequest
 *   200:     AdminSeries
 *   404:     { code: "SERIES_NOT_FOUND" }
 *   422:     { code: "VALIDATION_FAILED", details: { status: ["Add at least one test ..."] } }
 */
export async function updateSeries(id: string, request: UpdateSeriesRequest): Promise<AdminSeries> {
  if (!env.useMockApi) return http.put<AdminSeries>(`/admin/series/${encodeURIComponent(id)}`, request);
  return simulate(
    () => {
      requireAdmin();
      return changeSeries(id, request);
    },
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Changes the price, the MRP, how long the series stays open and how many tests are free.
 * Students who already bought keep what they paid.
 *
 * .NET: PUT /api/v1/admin/series/{id}/pricing
 *   body:    UpdatePricingRequest
 *   200:     AdminSeries
 *   404:     { code: "SERIES_NOT_FOUND" }
 *   422:     { code: "VALIDATION_FAILED", details: { mrp: ["The MRP cannot be lower than the selling price."] } }
 */
export async function updatePricing(id: string, request: UpdatePricingRequest): Promise<AdminSeries> {
  if (!env.useMockApi) return http.put<AdminSeries>(`/admin/series/${encodeURIComponent(id)}/pricing`, request);
  return simulate(
    () => {
      requireAdmin();
      return changePricing(id, request);
    },
    { minMs: 400, maxMs: 800 },
  );
}

/**
 * Adds a coupon code to a series.
 *
 * .NET: POST /api/v1/admin/series/{id}/coupons
 *   body:    CreateCouponRequest
 *   200:     AdminSeries   (with the new coupon in its list)
 *   422:     { code: "VALIDATION_FAILED", details: { code: ["This code is already in use."] } }
 */
export async function createCoupon(id: string, request: CreateCouponRequest): Promise<AdminSeries> {
  if (!env.useMockApi) return http.post<AdminSeries>(`/admin/series/${encodeURIComponent(id)}/coupons`, request);
  return simulate(
    () => {
      requireAdmin();
      return addCoupon(id, request);
    },
    { minMs: 400, maxMs: 800 },
  );
}
