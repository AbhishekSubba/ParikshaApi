export const APP_NAME = 'Pariksha';

export const SUPPORT_EMAIL = 'support@pariksha-demo.in';

export const STORAGE_KEYS = {
  session: 'exams.session',
  /** The key of a browser that takes papers without signing in. */
  guest: 'exams.guest',
  theme: 'exams.theme',
  language: 'exams.language',
  /** Set to "1" to make every mock API call fail, so error states can be tested. */
  mockFail: 'exams.mock.fail',
  /** The student's saved preferences in the demo build. */
  mockPrefs: 'exams.mock.studentPrefs',
  /** Attempts started or finished in the demo build, so a refresh does not lose them. */
  mockAttempts: 'exams.mock.attempts',
  /** Tests the student opened early with the demo button. */
  mockOpenedTests: 'exams.mock.openedTests',
  /** Questions the staff created or changed in the demo build, so a refresh does not lose them. */
  mockBank: 'exams.mock.questionBank',
  /** Tests, series, batches and students the staff changed in the demo build. */
  mockAdmin: 'exams.mock.adminData',
  /** Leads, follow-ups, payments, WhatsApp templates and staff the CRM changed in the demo build. */
  mockCrm: 'exams.mock.crmData',
  /** What the super admin deleted in the demo build, and who signed up in it. */
  mockPlatform: 'exams.mock.platform',
} as const;

/** The copy of an attempt kept on the device until the server has every answer. */
export const attemptDraftKey = (attemptId: string): string => `exams.attempt.draft.${attemptId}`;

export const DEFAULT_PAGE_SIZE = 10;

/** All dates and times in the app are shown in Indian Standard Time. */
export const TIME_ZONE = 'Asia/Kolkata';
export const LOCALE = 'en-IN';
