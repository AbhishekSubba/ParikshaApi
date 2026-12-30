import type { StaffRole, User } from '@/types';
import { crm } from './crm/store';
import { deletedAt, platformStore, savePlatformStore } from './deleted';

/**
 * People who can sign in. The email decides the role, exactly as the real API will do
 * when it matches the Google account to a student or staff record.
 */
/** The platform owner. The real one is made from Seed:SuperAdminEmail when the API starts. */
export const superAdminUser: User = { id: 'own-001', name: 'Platform Owner', email: 'owner@pariksha-demo.in', role: 'superadmin', roleLabel: 'Super admin' };

export const mockUsers: User[] = [
  {
    id: 'stu-001',
    name: 'Aarav Sharma',
    email: 'aarav.sharma27@gmail.com',
    role: 'student',
    phone: '9876543210',
    city: 'Pune',
    batchName: 'JEE 2027 · Pune morning',
    roleLabel: 'Student',
  },
  { id: 'stf-001', name: 'Neha Verma', email: 'neha.verma@pariksha-demo.in', role: 'admin', roleLabel: 'Admin' },
  { id: 'stf-002', name: 'Rajesh Kulkarni', email: 'rajesh.kulkarni.phy@gmail.com', role: 'teacher', roleLabel: 'Teacher · Physics' },
  { id: 'stf-003', name: 'Anita Choudhury', email: 'anita.choudhury.maths@gmail.com', role: 'teacher', roleLabel: 'Teacher · Maths' },
  { id: 'stf-004', name: 'Kavita Joshi', email: 'kavita.joshi.counsel@gmail.com', role: 'counsellor', roleLabel: 'Counsellor' },
  { id: 'stf-005', name: 'Suresh Pawar', email: 'suresh.pawar.crm@gmail.com', role: 'counsellor', roleLabel: 'Counsellor' },
  { id: 'stf-006', name: 'Sunil Rane', email: 'sunil.rane.accounts@gmail.com', role: 'accounts', roleLabel: 'Accounts' },
];

/** The accounts shown in the demo sign-in chooser, one for each role. */
export const demoAccounts: User[] = ['stu-001', 'own-001', 'stf-001', 'stf-002', 'stf-004', 'stf-006']
  .map((id) => [superAdminUser, ...mockUsers].find((u) => u.id === id))
  .filter((u): u is User => u !== undefined);

const roleLabels: Record<StaffRole, string> = { admin: 'Admin', teacher: 'Teacher', counsellor: 'Counsellor', accounts: 'Accounts' };

/**
 * The person an email belongs to. Staff the admin invited can sign in at once, a role the admin changed applies
 * from the next sign-in, and someone whose access was removed is no longer found. The real API does the same
 * with its staff table.
 */
export function findUserByEmail(email: string): User | undefined {
  const wanted = email.trim().toLowerCase();
  const staff = crm().staff;

  if (superAdminUser.email === wanted) return superAdminUser;

  const known = mockUsers.find((u) => u.email.toLowerCase() === wanted);
  if (known) {
    if (staff.removed.includes(known.id) || deletedAt('people', known.id)) return undefined;
    const change = staff.changes[known.id];
    return change && known.role !== 'student' ? { ...known, role: change.role, roleLabel: roleLabels[change.role] } : withApplication(known);
  }

  const invited = staff.invited.find((member) => member.email.toLowerCase() === wanted && !staff.removed.includes(member.id) && !deletedAt('people', member.id));
  if (!invited) {
    const joined = signedUpUsers().find((user) => user.email === wanted && !deletedAt('people', user.id));
    return joined && withApplication(joined);
  }
  const change = staff.changes[invited.id];
  const role = change?.role ?? invited.role;
  return { id: invited.id, name: invited.name, email: invited.email, role, roleLabel: roleLabels[role] };
}

/** Students who signed up in this browser. */
export function signedUpUsers(): User[] {
  return platformStore().signedUp;
}

/** Signs somebody in, or up: an email nobody has added joins as a student, as in the real API. */
export function findOrCreateUser(email: string): User {
  const found = findUserByEmail(email);
  if (found) return found;
  const address = email.trim().toLowerCase();
  const user: User = { id: `stu-new-${Date.now().toString(36)}`, name: address.split('@')[0] ?? address, email: address, role: 'student', roleLabel: 'Student' };
  const store = platformStore();
  savePlatformStore({ ...store, signedUp: [...store.signedUp, user] });
  return user;
}

/** Somebody who applied to teach is an applicant until an admin answers, and a teacher after a yes. */
export function withApplication(user: User): User {
  if (user.role !== 'student' && user.role !== 'applicant') return user;
  const latest = platformStore()
    .applications.filter((item) => item.userId === user.id)
    .sort((a, b) => b.appliedAt.localeCompare(a.appliedAt))[0];
  if (latest?.status === 'pending') return { ...user, role: 'applicant', roleLabel: 'Teacher applicant' };
  if (latest?.status === 'approved') return { ...user, role: 'teacher', roleLabel: `Teacher · ${latest.subjects}` };
  return { ...user, role: 'student', roleLabel: 'Student' };
}
