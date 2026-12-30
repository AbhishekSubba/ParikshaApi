import type { Id, IsoDateTime } from './common';

export type ApplicationStatus = 'pending' | 'approved' | 'rejected';

/** What a person sees about their own application to teach. */
export interface MyTeacherApplication {
  status: ApplicationStatus | 'none';
  qualification: string;
  subjects: string;
  /** Why it was rejected. */
  note?: string;
  appliedAt: IsoDateTime | null;
  decidedAt: IsoDateTime | null;
}

export interface ApplyAsTeacherRequest {
  /** The highest degree, for example "M.Sc. Physics". */
  qualification: string;
  subjects: string;
  experience: string;
  phone: string;
  /** The degree: PDF, JPG or PNG, 5 MB at most. */
  document: File;
}

/** An application on the staff page. The document is only named here. Opening it is a call of its own. */
export interface TeacherApplication {
  id: Id;
  name: string;
  email: string;
  qualification: string;
  subjects: string;
  experience: string;
  phone: string | null;
  status: ApplicationStatus;
  note: string | null;
  decidedBy: string;
  appliedAt: IsoDateTime;
  decidedAt: IsoDateTime | null;
  fileName: string;
  fileType: string;
  fileSize: number;
}
