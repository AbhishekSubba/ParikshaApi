import type { Role } from './auth';
import type { Id, IsoDateTime } from './common';
import type { ExamFamily } from './exam';

export type StaffRole = Exclude<Role, 'student' | 'superadmin' | 'applicant'>;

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

/** A subject a teacher makes tests of. */
export interface TeacherSubject {
  id: Id;
  exam: ExamFamily;
  name: string;
}

/** A subject to choose from, with the id the server knows it by. */
export interface SubjectChoice {
  exam: ExamFamily;
  subjects: { id: Id; name: string }[];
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
