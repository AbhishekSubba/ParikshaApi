import type { IsoDateTime } from './common';

/** What this browser holds while nobody is signed in, so it can take previous-year papers. */
export interface GuestSession {
  /** Kept in this browser and sent each time, so it stays the same visitor. */
  key: string;
  accessToken: string;
  accessTokenExpiresAt: IsoDateTime;
  /** Different papers started from this browser. */
  used: number;
  /** How many it may start before it has to sign in. */
  limit: number;
}
