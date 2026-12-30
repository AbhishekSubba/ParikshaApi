import type { User } from '@/types';

/**
 * The people the API creates on its first start when Seed:DemoData is on (see CRMApi/README.md).
 * The sign-in dialog lists them when the app talks to the real API with VITE_DEV_LOGIN=true. The names are only labels:
 * the API decides who each email really is. The super admin is the email you gave as Seed:SuperAdminEmail: type it under "Use another account".
 */
export const devAccounts: User[] = [
  { id: 'dev-student', name: 'Aarav Sharma', email: 'demo.student1@example.com', role: 'student', roleLabel: 'Student' },
  { id: 'dev-admin', name: 'Demo admin', email: 'demo.admin@example.com', role: 'admin', roleLabel: 'Admin' },
  { id: 'dev-teacher', name: 'Rajesh Kulkarni', email: 'demo.teacher@example.com', role: 'teacher', roleLabel: 'Teacher · Physics' },
  { id: 'dev-counsellor', name: 'Kavita Joshi', email: 'demo.counsellor@example.com', role: 'counsellor', roleLabel: 'Counsellor' },
  { id: 'dev-accounts', name: 'Sunil Rane', email: 'demo.accounts@example.com', role: 'accounts', roleLabel: 'Accounts' },
];
