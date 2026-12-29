import type { Role } from './auth';
import type { Id, IsoDateTime } from './common';

export type StaffRole = Exclude<Role, 'student'>;

export interface StaffMember {
  id: Id;
  name: string;
  email: string;
  role: StaffRole;
  /** What they look after, for example "Physics · JEE Pune". */
  area: string;
  /** Null for someone who was invited and has not signed in yet. */
  lastActiveAt: IsoDateTime | null;
  /** True for the person who is signed in. They cannot change their own role. */
  isYou: boolean;
}

export interface InviteStaffRequest {
  name: string;
  email: string;
  role: StaffRole;
  area: string;
}

export interface UpdateStaffRequest {
  role: StaffRole;
  area: string;
}

export type Permission =
  | 'view-students'
  | 'edit-questions'
  | 'publish-tests'
  | 'view-leads'
  | 'edit-leads'
  | 'collect-fees'
  | 'see-revenue'
  | 'send-whatsapp'
  | 'manage-staff';
