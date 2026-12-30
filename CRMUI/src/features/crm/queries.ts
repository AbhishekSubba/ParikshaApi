import { keepPreviousData, useMutation, useQuery, useQueryClient, type QueryClient } from '@tanstack/react-query';
import { addLeadEvent, createLead, getLead, listCounsellors, listLeadEvents, listLeads, moveLead, revealLeadPhone, sendLeadWhatsApp, updateLeadQuote } from '@/api/crmLeads.api';
import { completeFollowUp, getFollowUps, scheduleFollowUp } from '@/api/crmFollowUps.api';
import { exportFees, getFeePlan, listFees, recordPayment, sendFeeReminder } from '@/api/crmFees.api';
import { createCampaign, createTemplate, getWhatsAppOverview, updateTemplate } from '@/api/crmWhatsApp.api';
import { getTeacherSubjects, inviteStaff, listStaff, listSubjectChoices, removeStaff, setTeacherSubjects, updateStaff } from '@/api/crmStaff.api';
import type {
  AddLeadEventRequest,
  CreateCampaignRequest,
  CreateLeadRequest,
  FeeQuery,
  FollowUpQuery,
  Id,
  InviteStaffRequest,
  LeadList,
  LeadQuery,
  MoveLeadRequest,
  RecordPaymentRequest,
  SaveTemplateRequest,
  ScheduleFollowUpRequest,
  SendLeadWhatsAppRequest,
  UpdateQuoteRequest,
  UpdateStaffRequest,
} from '@/types';

export const crmKeys = {
  leads: ['crm', 'leads'] as const,
  leadList: (query: LeadQuery) => ['crm', 'leads', 'list', query] as const,
  lead: (id: string) => ['crm', 'leads', 'one', id] as const,
  leadEvents: (id: string) => ['crm', 'leads', 'events', id] as const,
  counsellors: ['crm', 'counsellors'] as const,
  followUps: ['crm', 'follow-ups'] as const,
  followUpBoard: (query: FollowUpQuery) => ['crm', 'follow-ups', 'board', query] as const,
  fees: ['crm', 'fees'] as const,
  feePage: (query: FeeQuery) => ['crm', 'fees', 'page', query] as const,
  feePlan: (id: string) => ['crm', 'fees', 'plan', id] as const,
  whatsapp: ['crm', 'whatsapp'] as const,
  staff: ['crm', 'staff'] as const,
};

// ------------------------------------------------------------------ Leads

/** Every lead for the board and the table. The old list stays on screen while a new filter loads. */
export function useLeadList(query: LeadQuery) {
  return useQuery({ queryKey: crmKeys.leadList(query), queryFn: () => listLeads(query), placeholderData: keepPreviousData });
}

export function useLead(id: string | undefined) {
  return useQuery({ queryKey: crmKeys.lead(id ?? ''), queryFn: () => getLead(id ?? ''), enabled: Boolean(id), retry: false });
}

export function useLeadEvents(id: string | undefined) {
  return useQuery({ queryKey: crmKeys.leadEvents(id ?? ''), queryFn: () => listLeadEvents(id ?? ''), enabled: Boolean(id), retry: false });
}

export function useCounsellors() {
  return useQuery({ queryKey: crmKeys.counsellors, queryFn: listCounsellors, staleTime: 5 * 60_000 });
}

/** Asks for the full number. Nothing is cached, so every look is a new request the server can record. */
export function useRevealPhone() {
  return useMutation({ mutationFn: (id: Id) => revealLeadPhone(id) });
}

function refreshLead(client: QueryClient, id: Id): void {
  void client.invalidateQueries({ queryKey: crmKeys.leads });
  void client.invalidateQueries({ queryKey: crmKeys.lead(id) });
  void client.invalidateQueries({ queryKey: crmKeys.leadEvents(id) });
  void client.invalidateQueries({ queryKey: crmKeys.followUps });
}

export function useCreateLead() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (request: CreateLeadRequest) => createLead(request),
    onSuccess: () => {
      void client.invalidateQueries({ queryKey: crmKeys.leads });
      void client.invalidateQueries({ queryKey: crmKeys.followUps });
    },
  });
}

interface MoveVariables {
  id: Id;
  request: MoveLeadRequest;
}

/**
 * Moves a lead to another stage. The card jumps to its new column at once and goes back if the server says no,
 * so dragging feels instant even on a slow network.
 */
export function useMoveLead() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ id, request }: MoveVariables) => moveLead(id, request),
    onMutate: async ({ id, request }) => {
      await client.cancelQueries({ queryKey: crmKeys.leads });
      const before = client.getQueriesData<LeadList>({ queryKey: ['crm', 'leads', 'list'] });
      client.setQueriesData<LeadList>({ queryKey: ['crm', 'leads', 'list'] }, (list) =>
        list ? { ...list, items: list.items.map((lead) => (lead.id === id ? { ...lead, stage: request.stage } : lead)) } : list,
      );
      return { before };
    },
    onError: (_error, _variables, context) => {
      for (const [key, data] of context?.before ?? []) client.setQueryData(key, data);
    },
    onSettled: (_data, _error, variables) => refreshLead(client, variables.id),
  });
}

export function useUpdateQuote(id: Id) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (request: UpdateQuoteRequest) => updateLeadQuote(id, request),
    onSuccess: () => refreshLead(client, id),
  });
}

export function useAddLeadEvent(id: Id) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (request: AddLeadEventRequest) => addLeadEvent(id, request),
    onSuccess: () => refreshLead(client, id),
  });
}

export function useSendLeadWhatsApp(id: Id) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (request: SendLeadWhatsAppRequest) => sendLeadWhatsApp(id, request),
    onSuccess: () => {
      refreshLead(client, id);
      void client.invalidateQueries({ queryKey: crmKeys.whatsapp });
    },
  });
}

// ------------------------------------------------------------------ Follow-ups

export function useFollowUpBoard(query: FollowUpQuery) {
  return useQuery({ queryKey: crmKeys.followUpBoard(query), queryFn: () => getFollowUps(query), placeholderData: keepPreviousData });
}

export function useScheduleFollowUp(leadId: Id) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (request: ScheduleFollowUpRequest) => scheduleFollowUp(leadId, request),
    onSuccess: () => refreshLead(client, leadId),
  });
}

export function useCompleteFollowUp() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ id }: { id: Id; leadId: Id }) => completeFollowUp(id),
    onSuccess: (_followUp, variables) => refreshLead(client, variables.leadId),
  });
}

// ------------------------------------------------------------------ Fees

export function useFeePage(query: FeeQuery) {
  return useQuery({ queryKey: crmKeys.feePage(query), queryFn: () => listFees(query), placeholderData: keepPreviousData });
}

export function useFeePlan(studentId: string | undefined) {
  return useQuery({ queryKey: crmKeys.feePlan(studentId ?? ''), queryFn: () => getFeePlan(studentId ?? ''), enabled: Boolean(studentId), retry: false });
}

export function useRecordPayment(studentId: Id) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (request: RecordPaymentRequest) => recordPayment(studentId, request),
    onSuccess: () => void client.invalidateQueries({ queryKey: crmKeys.fees }),
  });
}

export function useSendFeeReminder() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (studentId: Id) => sendFeeReminder(studentId),
    onSuccess: () => void client.invalidateQueries({ queryKey: crmKeys.whatsapp }),
  });
}

export function useExportFees() {
  return useMutation({ mutationFn: (query: FeeQuery) => exportFees(query) });
}

// ------------------------------------------------------------------ WhatsApp

export function useWhatsAppOverview() {
  return useQuery({ queryKey: crmKeys.whatsapp, queryFn: getWhatsAppOverview });
}

export function useCreateTemplate() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (request: SaveTemplateRequest) => createTemplate(request),
    onSuccess: () => void client.invalidateQueries({ queryKey: crmKeys.whatsapp }),
  });
}

export function useUpdateTemplate(id: Id) {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (request: SaveTemplateRequest) => updateTemplate(id, request),
    onSuccess: () => void client.invalidateQueries({ queryKey: crmKeys.whatsapp }),
  });
}

export function useCreateCampaign() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: (request: CreateCampaignRequest) => createCampaign(request),
    onSuccess: () => void client.invalidateQueries({ queryKey: crmKeys.whatsapp }),
  });
}

// ------------------------------------------------------------------ Staff

export function useStaff() {
  return useQuery({ queryKey: crmKeys.staff, queryFn: listStaff });
}

function refreshStaff(client: QueryClient): void {
  void client.invalidateQueries({ queryKey: crmKeys.staff });
  void client.invalidateQueries({ queryKey: crmKeys.counsellors });
}

export function useInviteStaff() {
  const client = useQueryClient();
  return useMutation({ mutationFn: (request: InviteStaffRequest) => inviteStaff(request), onSuccess: () => refreshStaff(client) });
}

export function useUpdateStaff(id: Id) {
  const client = useQueryClient();
  return useMutation({ mutationFn: (request: UpdateStaffRequest) => updateStaff(id, request), onSuccess: () => refreshStaff(client) });
}

export function useRemoveStaff() {
  const client = useQueryClient();
  return useMutation({ mutationFn: (id: Id) => removeStaff(id), onSuccess: () => refreshStaff(client) });
}

export function useSubjectChoices() {
  return useQuery({ queryKey: ['crm', 'subject-choices'], queryFn: listSubjectChoices, staleTime: 5 * 60_000 });
}

export function useTeacherSubjects(id: Id, enabled: boolean) {
  return useQuery({ queryKey: ['crm', 'teacher-subjects', id], queryFn: () => getTeacherSubjects(id), enabled });
}

export function useSetTeacherSubjects() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ id, subjectIds }: { id: Id; subjectIds: Id[] }) => setTeacherSubjects(id, subjectIds),
    onSuccess: (saved, { id }) => client.setQueryData(['crm', 'teacher-subjects', id], saved),
  });
}
