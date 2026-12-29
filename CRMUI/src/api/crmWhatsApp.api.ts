import { env } from '@/config/env';
import { createCampaign as saveCampaign, createTemplate as saveTemplate, getOverview as readOverview, updateTemplate as changeTemplate } from '@/mocks/crm/whatsapp';
import type { Campaign, CreateCampaignRequest, Id, SaveTemplateRequest, WhatsAppOverview, WhatsAppTemplate } from '@/types';
import { requirePermission } from './crmGuard';
import { http } from './http';
import { simulate } from './mock';

/**
 * Templates, recent campaigns and the groups a campaign can go to.
 *
 * .NET: GET /api/v1/crm/whatsapp
 *   200: WhatsAppOverview
 */
export async function getWhatsAppOverview(): Promise<WhatsAppOverview> {
  if (!env.useMockApi) return http.get<WhatsAppOverview>('/crm/whatsapp');
  return simulate(() => {
    requirePermission('send-whatsapp');
    return readOverview();
  });
}

/**
 * Sends a new template to WhatsApp for approval. It cannot be used until WhatsApp approves it.
 *
 * .NET: POST /api/v1/crm/whatsapp/templates
 *   body:    SaveTemplateRequest
 *   201:     WhatsAppTemplate   (status "in-review")
 *   422:     { code: "VALIDATION_FAILED", details: { body: ["WhatsApp would not accept [Foo]."] } }
 */
export async function createTemplate(request: SaveTemplateRequest): Promise<WhatsAppTemplate> {
  if (!env.useMockApi) return http.post<WhatsAppTemplate>('/crm/whatsapp/templates', request);
  return simulate(
    () => {
      requirePermission('send-whatsapp');
      return saveTemplate(request);
    },
    { minMs: 500, maxMs: 900 },
  );
}

/**
 * Changes a template and sends it for approval again.
 *
 * .NET: PUT /api/v1/crm/whatsapp/templates/{id}
 *   body:    SaveTemplateRequest
 *   200:     WhatsAppTemplate   (status "in-review")
 *   409:     { code: "TEMPLATE_IN_REVIEW" }
 */
export async function updateTemplate(id: Id, request: SaveTemplateRequest): Promise<WhatsAppTemplate> {
  if (!env.useMockApi) return http.put<WhatsAppTemplate>(`/crm/whatsapp/templates/${encodeURIComponent(id)}`, request);
  return simulate(
    () => {
      requirePermission('send-whatsapp');
      return changeTemplate(id, request);
    },
    { minMs: 500, maxMs: 900 },
  );
}

/**
 * Sends a template to a group now, at a chosen time, or keeps it as a draft.
 * Only people who agreed to WhatsApp messages receive it.
 *
 * .NET: POST /api/v1/crm/whatsapp/campaigns
 *   body:    CreateCampaignRequest
 *   201:     Campaign
 *   422:     { code: "VALIDATION_FAILED", details: { audience: ["Nobody in this group has agreed to WhatsApp messages."] } }
 */
export async function createCampaign(request: CreateCampaignRequest): Promise<Campaign> {
  if (!env.useMockApi) return http.post<Campaign>('/crm/whatsapp/campaigns', request);
  return simulate(
    () => saveCampaign(request, requirePermission('send-whatsapp')),
    { minMs: 600, maxMs: 1000 },
  );
}
