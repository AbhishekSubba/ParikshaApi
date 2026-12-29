import { env } from '@/config/env';
import { analyticsFor } from '@/mocks/admin/analytics';
import { dashboardData } from '@/mocks/admin/dashboard';
import { endedTests } from '@/mocks/admin/tests';
import type { AdminDashboardData, AdminTestRow, AnalyticsQuery, TestAnalytics } from '@/types';
import { requireStaff } from './adminGuard';
import { http } from './http';
import { simulate } from './mock';
import { withQuery } from './query';

/**
 * The admin home screen in one call.
 *
 * .NET: GET /api/v1/admin/dashboard
 *   200: AdminDashboardData
 */
export async function getAdminDashboard(): Promise<AdminDashboardData> {
  if (!env.useMockApi) return http.get<AdminDashboardData>('/admin/dashboard');
  return simulate(() => {
    requireStaff();
    return dashboardData();
  });
}

/**
 * Tests that have ended, newest first. The analytics screen offers these.
 *
 * .NET: GET /api/v1/admin/analytics/tests
 *   200: AdminTestRow[]
 */
export async function listAnalyticsTests(): Promise<AdminTestRow[]> {
  if (!env.useMockApi) return http.get<AdminTestRow[]>('/admin/analytics/tests');
  return simulate(() => {
    requireStaff();
    return endedTests();
  });
}

/**
 * Results of one test that has ended, for every batch or for one.
 *
 * .NET: GET /api/v1/admin/analytics/tests/{testId}?batchId=
 *   200: TestAnalytics
 *   404: { code: "TEST_NOT_FOUND" }
 *   409: { code: "TEST_NOT_FINISHED" }
 */
export async function getTestAnalytics(query: AnalyticsQuery): Promise<TestAnalytics> {
  if (!env.useMockApi) {
    return http.get<TestAnalytics>(withQuery(`/admin/analytics/tests/${encodeURIComponent(query.testId)}`, { batchId: query.batchId }));
  }
  return simulate(() => {
    requireStaff();
    return analyticsFor(query);
  });
}
