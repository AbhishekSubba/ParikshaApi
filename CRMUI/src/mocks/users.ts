import type { StaffRole, User } from '@/types';
import { crm } from './crm/store';

/**
 * People who can sign in. The email decides the role, exactly as the real API will do
 * when it matches the Google account to a student or staff record.
 */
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
  { id: 'stf-001', name: 'Neha Verma', email: 'neha.verma@pariksha-demo.in', role: 'admin', roleLabel: 'Institute admin' },
  { id: 'stf-002', name: 'Rajesh Kulkarni', email: 'rajesh.kulkarni.phy@gmail.com', role: 'teacher', roleLabel: 'Teacher · Physics' },
  { id: 'stf-003', name: 'Anita Choudhury', email: 'anita.choudhury.maths@gmail.com', role: 'teacher', roleLabel: 'Teacher · Maths' },
  { id: 'stf-004', name: 'Kavita Joshi', email: 'kavita.joshi.counsel@gmail.com', role: 'counsellor', roleLabel: 'Counsellor' },
  { id: 'stf-005', name: 'Suresh Pawar', email: 'suresh.pawar.crm@gmail.com', role: 'counsellor', roleLabel: 'Counsellor' },
  { id: 'stf-006', name: 'Sunil Rane', email: 'sunil.rane.accounts@gmail.com', role: 'accounts', roleLabel: 'Accounts' },
];

/** The accounts shown in the demo sign-in chooser, one for each role. */
export const demoAccounts: User[] = ['stu-001', 'stf-001', 'stf-002', 'stf-004', 'stf-006']
  .map((id) => mockUsers.find((u) => u.id === id))
  .filter((u): u is User => u !== undefined);

const roleLabels: Record<StaffRole, string> = { admin: 'Institute admin', teacher: 'Teacher', counsellor: 'Counsellor', accounts: 'Accounts' };

/**
 * The person an email belongs to. Staff the admin invited can sign in at once, a role the admin changed applies
 * from the next sign-in, and someone whose access was removed is no longer found. The real API does the same
 * with its staff table.
 */
export function findUserByEmail(email: string): User | undefined {
  const wanted = email.trim().toLowerCase();
  const staff = crm().staff;

  const known = mockUsers.find((u) => u.email.toLowerCase() === wanted);
  if (known) {
    if (staff.removed.includes(known.id)) return undefined;
    const change = staff.changes[known.id];
    return change && known.role !== 'student' ? { ...known, role: change.role, roleLabel: roleLabels[change.role] } : known;
  }

  const invited = staff.invited.find((member) => member.email.toLowerCase() === wanted && !staff.removed.includes(member.id));
  if (!invited) return undefined;
  const change = staff.changes[invited.id];
  const role = change?.role ?? invited.role;
  return { id: invited.id, name: invited.name, email: invited.email, role, roleLabel: roleLabels[role] };
}
