import { lazy, Suspense, type ReactNode } from 'react';
import { createBrowserRouter, type RouteObject } from 'react-router-dom';
import { NotFound } from '@/components/common/NotFound';
import { RouteError } from '@/components/common/RouteError';
import { ApplyTeacherPage } from '@/features/apply/ApplyTeacherPage';
import { AttemptPage } from '@/features/attempt/AttemptPage';
import { InstructionsPage } from '@/features/attempt/InstructionsPage';
import { LandingPage } from '@/features/public/LandingPage';
import { LoginPage } from '@/features/public/LoginPage';
import { PricingPage } from '@/features/public/PricingPage';
import { SeriesDetailPage } from '@/features/public/SeriesDetailPage';
import { SeriesListPage } from '@/features/public/SeriesListPage';
import { BookmarksPage } from '@/features/student/BookmarksPage';
import { DashboardPage } from '@/features/student/DashboardPage';
import { ResultPage } from '@/features/result/ResultPage';
import { LeaderboardPage } from '@/features/student/LeaderboardPage';
import { MyTestsPage } from '@/features/student/MyTestsPage';
import { PaymentsPage } from '@/features/student/PaymentsPage';
import { ProfilePage } from '@/features/student/ProfilePage';
import { adminRoles, rolesWith, staffRoles, testMakerRoles } from '@/lib/permissions';
import type { Role } from '@/types';
import { RedirectIfAuthed, RequireRole } from './guards';
import { PublicLayout } from './layouts/PublicLayout';
import { StaffLayout } from './layouts/StaffLayout';
import { StudentLayout } from './layouts/StudentLayout';
import { ResultLayout } from './layouts/ResultLayout';
import { StudentOrGuest } from './StudentOrGuest';
import { paths } from './paths';
import { RouteLoading } from './RouteLoading';

// The admin screens carry the editor, the Excel reader and most of the charts, which students never need.
// Each one is downloaded when it is first opened, so the student app stays light.
const AdminDashboardPage = lazy(() => import('@/features/admin/dashboard/AdminDashboardPage').then((m) => ({ default: m.AdminDashboardPage })));
const QuestionBankPage = lazy(() => import('@/features/admin/questions/QuestionBankPage').then((m) => ({ default: m.QuestionBankPage })));
const QuestionEditorPage = lazy(() => import('@/features/admin/questions/QuestionEditorPage').then((m) => ({ default: m.QuestionEditorPage })));
const ImportPage = lazy(() => import('@/features/admin/import/ImportPage').then((m) => ({ default: m.ImportPage })));
const TestsPage = lazy(() => import('@/features/admin/tests/TestsPage').then((m) => ({ default: m.TestsPage })));
const TestBuilderPage = lazy(() => import('@/features/admin/tests/TestBuilderPage').then((m) => ({ default: m.TestBuilderPage })));
const SeriesPage = lazy(() => import('@/features/admin/series/SeriesPage').then((m) => ({ default: m.SeriesPage })));
const StudentsPage = lazy(() => import('@/features/admin/students/StudentsPage').then((m) => ({ default: m.StudentsPage })));
const BatchesPage = lazy(() => import('@/features/admin/batches/BatchesPage').then((m) => ({ default: m.BatchesPage })));
const AnalyticsPage = lazy(() => import('@/features/admin/analytics/AnalyticsPage').then((m) => ({ default: m.AnalyticsPage })));

// The super admin's screens.
const PlatformOverviewPage = lazy(() => import('@/features/platform/PlatformOverviewPage').then((m) => ({ default: m.PlatformOverviewPage })));
const ManagePage = lazy(() => import('@/features/platform/ManagePage').then((m) => ({ default: m.ManagePage })));
const AuditPage = lazy(() => import('@/features/platform/AuditPage').then((m) => ({ default: m.AuditPage })));

// The CRM screens are for staff only, so they are downloaded when first opened too.
const LeadsPage = lazy(() => import('@/features/crm/LeadsPage').then((m) => ({ default: m.LeadsPage })));
const LeadDetailPage = lazy(() => import('@/features/crm/LeadDetailPage').then((m) => ({ default: m.LeadDetailPage })));
const FollowUpsPage = lazy(() => import('@/features/crm/FollowUpsPage').then((m) => ({ default: m.FollowUpsPage })));
const FeesPage = lazy(() => import('@/features/crm/FeesPage').then((m) => ({ default: m.FeesPage })));
const WhatsAppPage = lazy(() => import('@/features/crm/WhatsAppPage').then((m) => ({ default: m.WhatsAppPage })));
const StaffPage = lazy(() => import('@/features/crm/StaffPage').then((m) => ({ default: m.StaffPage })));


/** Wraps one staff screen so only the listed roles can open it. */
function only(roles: readonly Role[], element: ReactNode): ReactNode {
  return <RequireRole roles={roles}>{element}</RequireRole>;
}

/** The same, for a screen whose code is downloaded on first use. */
function onlyLazy(roles: readonly Role[], element: ReactNode): ReactNode {
  return only(roles, <Suspense fallback={<RouteLoading />}>{element}</Suspense>);
}

const publicRoutes: RouteObject[] = [
  { path: paths.landing, element: <LandingPage /> },
  { path: paths.seriesList, element: <SeriesListPage /> },
  { path: '/series/:slug', element: <SeriesDetailPage /> },
  { path: paths.pricing, element: <PricingPage /> },
  { path: paths.teach, element: <ApplyTeacherPage /> },
  {
    path: paths.login,
    element: (
      <RedirectIfAuthed>
        <LoginPage />
      </RedirectIfAuthed>
    ),
  },
];

const studentRoutes: RouteObject[] = [
  { path: paths.student.dashboard, element: <DashboardPage /> },
  { path: paths.student.mySeries, element: <MyTestsPage /> },
  { path: paths.student.leaderboard, element: <LeaderboardPage /> },
  { path: paths.student.bookmarks, element: <BookmarksPage /> },
  { path: paths.student.payments, element: <PaymentsPage /> },
  { path: paths.student.profile, element: <ProfilePage /> },
];

const staffRoutes: RouteObject[] = [
  { path: paths.platform.overview, element: onlyLazy(['superadmin'], <PlatformOverviewPage />) },
  { path: paths.platform.manage, element: onlyLazy(['superadmin'], <ManagePage />) },
  { path: paths.platform.audit, element: onlyLazy(adminRoles, <AuditPage />) },

  { path: paths.admin.dashboard, element: onlyLazy(testMakerRoles, <AdminDashboardPage />) },
  { path: paths.admin.questions, element: onlyLazy(testMakerRoles, <QuestionBankPage />) },
  { path: paths.admin.questionNew, element: onlyLazy(testMakerRoles, <QuestionEditorPage />) },
  { path: paths.admin.questionImport, element: onlyLazy(testMakerRoles, <ImportPage kind="questions" />) },
  { path: paths.admin.questionEdit(':questionId'), element: onlyLazy(testMakerRoles, <QuestionEditorPage />) },
  { path: paths.admin.tests, element: onlyLazy(testMakerRoles, <TestsPage />) },
  { path: paths.admin.testNew, element: onlyLazy(testMakerRoles, <TestBuilderPage />) },
  { path: paths.admin.testBuilder(':testId'), element: onlyLazy(testMakerRoles, <TestBuilderPage />) },
  { path: paths.admin.series, element: onlyLazy(adminRoles, <SeriesPage />) },
  { path: paths.admin.students, element: onlyLazy(adminRoles, <StudentsPage />) },
  { path: paths.admin.studentImport, element: onlyLazy(adminRoles, <ImportPage kind="students" />) },
  { path: paths.admin.batches, element: onlyLazy(testMakerRoles, <BatchesPage />) },
  { path: paths.admin.analytics, element: onlyLazy(testMakerRoles, <AnalyticsPage />) },

  // Who may open each CRM screen comes from the permission matrix, so the menu and the routes cannot disagree.
  { path: paths.crm.leads, element: onlyLazy(rolesWith('view-leads'), <LeadsPage />) },
  { path: paths.crm.leadDetail(':leadId'), element: onlyLazy(rolesWith('view-leads'), <LeadDetailPage />) },
  { path: paths.crm.followUps, element: onlyLazy(rolesWith('view-leads'), <FollowUpsPage />) },
  { path: paths.crm.fees, element: onlyLazy(rolesWith('collect-fees', 'see-revenue'), <FeesPage />) },
  { path: paths.crm.whatsapp, element: onlyLazy(rolesWith('send-whatsapp'), <WhatsAppPage />) },
  { path: paths.crm.staff, element: onlyLazy(rolesWith('manage-staff'), <StaffPage />) },
];

export const router = createBrowserRouter([
  {
    errorElement: <RouteError />,
    children: [
      { element: <PublicLayout />, children: publicRoutes },

      {
        element: (
          <RequireRole roles={['student']}>
            <StudentLayout />
          </RequireRole>
        ),
        children: studentRoutes,
      },
      // The instructions and the exam have no app shell, so nothing pulls the student away from the paper.
      // A visitor who has not signed in may take previous-year papers, so these three screens are open to them too.
      { path: '/app/tests/:testId/instructions', element: <StudentOrGuest><InstructionsPage /></StudentOrGuest> },
      { path: '/app/attempt/:attemptId', element: <StudentOrGuest><AttemptPage /></StudentOrGuest> },
      { element: <ResultLayout />, children: [{ path: paths.student.result(':attemptId'), element: <StudentOrGuest><ResultPage /></StudentOrGuest> }] },

      {
        element: (
          <RequireRole roles={staffRoles}>
            <StaffLayout />
          </RequireRole>
        ),
        children: staffRoutes,
      },

      { path: '*', element: <NotFound /> },
    ],
  },
]);
