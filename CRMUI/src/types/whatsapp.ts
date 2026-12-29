import type { Id, IsoDate, IsoDateTime } from './common';

export type TemplateStatus = 'approved' | 'in-review' | 'rejected';

/** The words a template can carry in square brackets. Each is filled from the student's record. */
export type TemplateVariable = 'Student name' | 'Amount' | 'Batch name' | 'Due date' | 'Test name' | 'Test time';

export interface WhatsAppTemplate {
  id: Id;
  name: string;
  /** Variables are written in square brackets: "Hello [Student name]". */
  body: string;
  variables: TemplateVariable[];
  status: TemplateStatus;
  usedCount: number;
  /** The day it was sent for approval. Shown while it is in review. */
  submittedOn?: IsoDate;
  /** The reason WhatsApp gave when it said no. */
  rejectionReason?: string;
  /** Who the message is usually for. The preview offers to send it there. */
  suggestedAudience?: string;
}

export interface SaveTemplateRequest {
  name: string;
  body: string;
}

export type CampaignStatus = 'sent' | 'scheduled' | 'draft';

export interface Campaign {
  id: Id;
  name: string;
  templateId: Id;
  templateName: string;
  audienceKey: string;
  /** The batch name, when the audience is one batch. */
  audienceName?: string;
  recipients: number;
  /** When it went out, or when it will. */
  scheduledAt: IsoDateTime;
  delivered?: number;
  read?: number;
  replied?: number;
  status: CampaignStatus;
}

/** A group of students a campaign can go to. Only those who agreed to WhatsApp are counted in `recipients`. */
export interface AudienceOption {
  /** "overdue-fees", "all-students" or "batch:<id>". */
  key: string;
  /** The batch name, when the audience is one batch. */
  name?: string;
  recipients: number;
  /** Students in the group who did not agree, so they are skipped. */
  skipped: number;
}

export interface WhatsAppOverview {
  templates: WhatsAppTemplate[];
  campaigns: Campaign[];
  audiences: AudienceOption[];
}

export interface CreateCampaignRequest {
  name: string;
  templateId: Id;
  audience: string;
  when: 'now' | 'later' | 'draft';
  /** Required when `when` is "later". */
  scheduledAt?: IsoDateTime;
}
