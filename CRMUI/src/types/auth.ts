import type { Id, IsoDateTime } from './common';

export type Role = 'student' | 'teacher' | 'admin' | 'counsellor' | 'accounts';

export interface User {
  id: Id;
  name: string;
  /** The Google account email. It decides the role. */
  email: string;
  role: Role;
  phone?: string;
  city?: string;
  avatarUrl?: string | null;
  /** Shown under the name, for example "Teacher · Physics". */
  roleLabel?: string;
  /** Students only. */
  batchName?: string | null;
  /** The institute's slug. Sent by the real API, not by the mock. */
  tenantSlug?: string | null;
}

export interface Session {
  user: User;
  issuedAt: IsoDateTime;
  /** JWT issued by the .NET API. Mock sessions carry a fake value. */
  accessToken?: string;
  /** When the access token stops working (real API only). */
  accessTokenExpiresAt?: IsoDateTime;
  /** Swapped for a new session by POST /auth/refresh when the access token has expired (real API only). */
  refreshToken?: string;
  refreshTokenExpiresAt?: IsoDateTime;
}
