/**
 * Every URL in the app, in one place. Use these, never hand-typed strings.
 * Functions build URLs that carry an id.
 */
export const paths = {
  // Public
  landing: '/',
  seriesList: '/series',
  previousYearPapers: '/series?kind=previous-year',
  seriesDetail: (slug: string) => `/series/${slug}`,
  pricing: '/pricing',
  login: '/login',
  /** Applying to teach. */
  teach: '/teach',

  // Student
  student: {
    dashboard: '/app',
    mySeries: '/app/series',
    instructions: (testId: string) => `/app/tests/${testId}/instructions`,
    attempt: (attemptId: string) => `/app/attempt/${attemptId}`,
    result: (attemptId: string) => `/app/results/${attemptId}`,
    leaderboard: '/app/leaderboard',
    bookmarks: '/app/bookmarks',
    payments: '/app/payments',
    profile: '/app/profile',
  },

  // Admin and teacher
  admin: {
    dashboard: '/admin',
    questions: '/admin/questions',
    questionNew: '/admin/questions/new',
    questionEdit: (questionId: string) => `/admin/questions/${questionId}`,
    questionImport: '/admin/questions/import',
    tests: '/admin/tests',
    testNew: '/admin/tests/new',
    testBuilder: (testId: string) => `/admin/tests/${testId}`,
    series: '/admin/series',
    students: '/admin/students',
    studentImport: '/admin/students/import',
    batches: '/admin/batches',
    analytics: '/admin/analytics',
  },

  // The super admin's screens, and the audit log
  platform: {
    overview: '/platform',
    manage: '/platform/manage',
    audit: '/platform/audit',
  },

  // CRM
  crm: {
    leads: '/crm/leads',
    leadDetail: (leadId: string) => `/crm/leads/${leadId}`,
    followUps: '/crm/follow-ups',
    fees: '/crm/fees',
    whatsapp: '/crm/whatsapp',
    staff: '/crm/staff',
  },
} as const;
