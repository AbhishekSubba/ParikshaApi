import type { Id, IsoDateTime, PageQuery } from './common';

/** The numbers on the SuperAdmin's home screen. */
export interface PlatformOverview {
  admins: number;
  teachers: number;
  counsellors: number;
  accounts: number;
  students: number;
  studentsThisWeek: number;
  /** Browsers that took papers without signing in. */
  guestsThisWeek: number;
  testSeries: number;
  previousYearSeries: number;
  testsDraft: number;
  testsToCheck: number;
  testsApproved: number;
  testsScheduled: number;
  testsLive: number;
  questions: number;
  attemptsThisWeek: number;
  openLeads: number;
  /** People who applied to teach and wait for an answer. */
  teacherApplications: number;
}

/** What the SuperAdmin can delete and bring back. Payments, receipts and the audit log are records, so they are not here. */
export type PlatformKind = 'people' | 'tests' | 'series' | 'questions' | 'batches' | 'leads' | 'coupons';

export interface PlatformItem {
  id: Id;
  title: string;
  detail: string;
  /** A role for people, a status or a stage for the rest. */
  tag: string;
  createdAt: IsoDateTime;
  deletedAt: IsoDateTime | null;
  /** False for a super admin. */
  canDelete: boolean;
}

export interface PlatformItemsQuery extends PageQuery {
  /** true lists what was deleted. */
  deleted?: boolean;
}

/** One line of the audit log: who changed what. */
export interface AuditEntry {
  id: Id;
  at: IsoDateTime;
  actorName: string;
  /** The role as the server stores it, for example "SuperAdmin". */
  actorRole: string;
  /** "admin-staff.create" */
  action: string;
  method: string;
  path: string;
  statusCode: number;
}

export interface AuditQuery extends PageQuery {
  /** The start of an action's name. */
  action?: string;
}
