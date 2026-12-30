import { STORAGE_KEYS } from '@/config/constants';
import { readJson, writeJson } from '@/lib/storage';
import type {
  Campaign,
  ExamId,
  FeePayment,
  FollowUp,
  Id,
  IsoDateTime,
  LeadEvent,
  LeadLevel,
  LeadSource,
  LeadStage,
  LostReason,
  StaffMember,
  StaffRole,
  WhatsAppTemplate,
} from '@/types';

/** A lead as the server keeps it. The screens only ever see it through LeadSummary and LeadDetail. */
export interface LeadRecord {
  id: Id;
  name: string;
  /** Ten digits, as the family gave it. Never sent to the screens until someone asks to see it. */
  phone: string;
  email?: string;
  city: string;
  parentName?: string;
  preferredBatch?: string;
  referredBy?: string;
  whatsappOptIn: boolean;
  programId: ExamId;
  targetYear: number | null;
  level: LeadLevel;
  source: LeadSource;
  stage: LeadStage;
  courseFee: number;
  scholarshipPercent: number;
  admissionPayment: number;
  instalmentCount: number;
  counsellorId: Id;
  createdAt: IsoDateTime;
  lostReason?: LostReason;
  lostNote?: string;
}

/** What can change on a lead after it exists. `null` clears a value. */
export interface LeadChanges {
  stage?: LeadStage;
  lostReason?: LostReason | null;
  lostNote?: string | null;
  courseFee?: number;
  scholarshipPercent?: number;
  admissionPayment?: number;
  instalmentCount?: number;
}

/** A template as stored. The mock approves a new one after a short wait, the way WhatsApp does in a day or two. */
export interface StoredTemplate extends WhatsAppTemplate {
  submittedAtMs?: number;
}

export interface CrmOverlay {
  leads: { created: LeadRecord[]; edited: Record<Id, LeadChanges> };
  /** Entries added after the demo opened, oldest first, for any lead. */
  events: Record<Id, LeadEvent[]>;
  followUps: { created: FollowUp[]; doneAt: Record<Id, IsoDateTime> };
  /** Payments recorded in this browser, oldest first, for each student. */
  fees: { payments: Record<Id, FeePayment[]> };
  whatsapp: {
    templates: { created: StoredTemplate[]; edited: Record<Id, Partial<StoredTemplate>> };
    campaigns: Campaign[];
    /** Messages sent from this browser, added to the "used" count of each template. */
    uses: Record<Id, number>;
  };
  staff: {
    invited: Omit<StaffMember, 'isYou'>[];
    changes: Record<Id, { role: StaffRole; area: string }>;
    removed: Id[];
    /** A teacher's own subjects, once somebody chose them here. */
    subjects?: Record<Id, Id[]>;
  };
}

const emptyOverlay = (): CrmOverlay => ({
  leads: { created: [], edited: {} },
  events: {},
  followUps: { created: [], doneAt: {} },
  fees: { payments: {} },
  whatsapp: { templates: { created: [], edited: {} }, campaigns: [], uses: {} },
  staff: { invited: [], changes: {}, removed: [] },
});

let current: CrmOverlay | undefined;

/**
 * Everything the CRM screens change in this browser, kept in one localStorage entry.
 * The generated starting data never changes. These are the differences on top of it.
 * The real API keeps all of this in its database.
 */
export function crm(): CrmOverlay {
  if (!current) {
    const saved = readJson<Partial<CrmOverlay>>(STORAGE_KEYS.mockCrm, {});
    const empty = emptyOverlay();
    current = {
      leads: { ...empty.leads, ...saved.leads },
      events: { ...empty.events, ...saved.events },
      followUps: { ...empty.followUps, ...saved.followUps },
      fees: { ...empty.fees, ...saved.fees },
      whatsapp: {
        templates: { ...empty.whatsapp.templates, ...saved.whatsapp?.templates },
        campaigns: saved.whatsapp?.campaigns ?? empty.whatsapp.campaigns,
        uses: saved.whatsapp?.uses ?? empty.whatsapp.uses,
      },
      staff: { ...empty.staff, ...saved.staff },
    };
  }
  return current;
}

export function persistCrm(): void {
  writeJson(STORAGE_KEYS.mockCrm, crm());
}

/** Clears this browser's CRM changes. Used by the checks of the mock. */
export function resetCrmStore(): void {
  current = emptyOverlay();
  persistCrm();
}
