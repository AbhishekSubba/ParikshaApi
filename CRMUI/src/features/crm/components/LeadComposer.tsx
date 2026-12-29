import { forwardRef, useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Select } from '@/components/ui/select';
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs';
import { Textarea } from '@/components/ui/textarea';
import { callOutcomes, followUpKinds } from '@/config/crm';
import { formatINR } from '@/lib/format';
import { fromLocalInput } from '@/lib/ist';
import { fillTemplate, templateParts } from '@/lib/templates';
import { callSchema, followUpSchema, noteSchema, type CallForm, type FollowUpForm, type NoteForm } from '@/schemas/crm.schema';
import type { LeadDetail } from '@/types';
import { Field } from '../../admin/components/Field';
import { applyServerErrors } from '../../admin/lib/serverErrors';
import { useAddLeadEvent, useScheduleFollowUp, useSendLeadWhatsApp, useWhatsAppOverview } from '../queries';

export type ComposerTab = 'note' | 'call' | 'whatsapp' | 'follow-up';

function FormError({ message }: { message: string | null }) {
  if (!message) return null;
  return (
    <p role="alert" className="rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
      {message}
    </p>
  );
}

function NoteTab({ leadId }: { leadId: string }) {
  const { t } = useTranslation();
  const add = useAddLeadEvent(leadId);
  const [formError, setFormError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors },
  } = useForm<NoteForm>({ resolver: zodResolver(noteSchema), defaultValues: { text: '' } });

  function submit(values: NoteForm): void {
    setFormError(null);
    add.mutate(
      { kind: 'note', text: values.text },
      {
        onSuccess: () => {
          toast.success(t('crm.composer.noteSaved'));
          reset({ text: '' });
        },
        onError: (error) => {
          if (!applyServerErrors(error, setError, ['text'])) setFormError(errorMessage(error));
        },
      },
    );
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-3">
      <Field id="note-text" label={t('crm.composer.note')} error={errors.text?.message}>
        {(control) => <Textarea {...control} rows={3} maxLength={600} placeholder={t('crm.composer.notePlaceholder')} {...register('text')} />}
      </Field>
      <FormError message={formError} />
      <div className="flex justify-end">
        <Button type="submit" loading={add.isPending}>
          {t('crm.composer.saveNote')}
        </Button>
      </div>
    </form>
  );
}

function CallTab({ leadId }: { leadId: string }) {
  const { t } = useTranslation();
  const add = useAddLeadEvent(leadId);
  const [formError, setFormError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors },
  } = useForm<CallForm>({ resolver: zodResolver(callSchema), defaultValues: { outcome: 'spoke', minutes: 5, text: '' } });

  function submit(values: CallForm): void {
    setFormError(null);
    add.mutate(
      { kind: 'call', outcome: values.outcome, minutes: values.minutes, text: values.text },
      {
        onSuccess: () => {
          toast.success(t('crm.composer.callSaved'));
          reset({ outcome: 'spoke', minutes: 5, text: '' });
        },
        onError: (error) => {
          if (!applyServerErrors(error, setError, ['text', 'minutes'])) setFormError(errorMessage(error));
        },
      },
    );
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-3">
      <div className="grid gap-3 sm:grid-cols-2">
        <Field id="call-outcome" label={t('crm.composer.outcome')} error={errors.outcome?.message}>
          {(control) => (
            <Select {...control} {...register('outcome')}>
              {callOutcomes.map((outcome) => (
                <option key={outcome} value={outcome}>
                  {t(`crm.callOutcome.${outcome}`)}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <Field id="call-minutes" label={t('crm.composer.minutes')} error={errors.minutes?.message}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={0} max={180} {...register('minutes', { valueAsNumber: true })} />}
        </Field>
      </div>
      <Field id="call-text" label={t('crm.composer.callNote')} error={errors.text?.message}>
        {(control) => <Textarea {...control} rows={3} maxLength={600} placeholder={t('crm.composer.callPlaceholder')} {...register('text')} />}
      </Field>
      <FormError message={formError} />
      <div className="flex justify-end">
        <Button type="submit" loading={add.isPending}>
          {t('crm.composer.saveCall')}
        </Button>
      </div>
    </form>
  );
}

function WhatsAppTab({ lead }: { lead: LeadDetail }) {
  const { t } = useTranslation();
  const overview = useWhatsAppOverview();
  const send = useSendLeadWhatsApp(lead.id);
  const [templateId, setTemplateId] = useState('');
  const approved = (overview.data?.templates ?? []).filter((template) => template.status === 'approved');
  const chosen = approved.find((template) => template.id === templateId);

  if (!lead.whatsappOptIn) {
    return (
      <p role="note" className="rounded-xl bg-warning-soft p-3 text-sm font-semibold text-warning-text">
        {t('crm.composer.noConsent', { name: lead.name })}
      </p>
    );
  }

  const preview = chosen
    ? fillTemplate(chosen.body, {
        'Student name': lead.name,
        Amount: formatINR(lead.quote.payable),
        'Batch name': lead.preferredBatch ?? '',
      })
    : '';

  function submit(): void {
    if (!chosen) return;
    send.mutate(
      { templateId: chosen.id },
      {
        onSuccess: () => {
          toast.success(t('crm.composer.whatsappSent', { name: lead.name }));
          setTemplateId('');
        },
        onError: (error) => toast.error(errorMessage(error)),
      },
    );
  }

  return (
    <div className="space-y-3">
      <div className="space-y-1.5">
        <label htmlFor="wa-template" className="text-sm font-semibold">
          {t('crm.composer.template')}
        </label>
        <Select id="wa-template" value={templateId} onChange={(event) => setTemplateId(event.target.value)} disabled={overview.isPending}>
          <option value="">{overview.isError ? t('crm.composer.templatesFailed') : t('crm.composer.chooseTemplate')}</option>
          {approved.map((template) => (
            <option key={template.id} value={template.id}>
              {template.name}
            </option>
          ))}
        </Select>
      </div>
      {chosen ? (
        <div className="rounded-xl bg-muted p-3 text-sm">
          <p className="mb-1 text-xs font-semibold text-muted-foreground">{t('crm.composer.preview')}</p>
          <p className="whitespace-pre-line">
            {templateParts(preview).map((part, index) =>
              part.variable ? (
                <strong key={index}>{part.text}</strong>
              ) : (
                <span key={index}>{part.text}</span>
              ),
            )}
          </p>
        </div>
      ) : null}
      <div className="flex justify-end">
        <Button onClick={submit} disabled={!chosen} loading={send.isPending}>
          {t('crm.composer.sendWhatsApp')}
        </Button>
      </div>
    </div>
  );
}

function FollowUpTab({ lead }: { lead: LeadDetail }) {
  const { t } = useTranslation();
  const schedule = useScheduleFollowUp(lead.id);
  const [formError, setFormError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    reset,
    setError,
    formState: { errors },
  } = useForm<FollowUpForm>({ resolver: zodResolver(followUpSchema), defaultValues: { kind: 'call', dueAt: '', note: '' } });

  const closed = lead.stage === 'admitted' || lead.stage === 'lost';
  if (closed) {
    return (
      <p role="note" className="rounded-xl bg-muted p-3 text-sm text-muted-foreground">
        {t('crm.composer.closed')}
      </p>
    );
  }

  function submit(values: FollowUpForm): void {
    setFormError(null);
    const dueAt = fromLocalInput(values.dueAt);
    if (!dueAt) return;
    schedule.mutate(
      { kind: values.kind, dueAt, note: values.note },
      {
        onSuccess: () => {
          toast.success(t('crm.composer.followUpSaved'));
          reset({ kind: 'call', dueAt: '', note: '' });
        },
        onError: (error) => {
          if (!applyServerErrors(error, setError, ['dueAt', 'note'])) setFormError(errorMessage(error));
        },
      },
    );
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-3">
      <div className="grid gap-3 sm:grid-cols-2">
        <Field id="fu-kind" label={t('crm.composer.kind')} error={errors.kind?.message}>
          {(control) => (
            <Select {...control} {...register('kind')}>
              {followUpKinds.map((kind) => (
                <option key={kind} value={kind}>
                  {t(`crm.kind.${kind}`)}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <Field id="fu-due" label={t('crm.composer.dueAt')} error={errors.dueAt?.message}>
          {(control) => <Input {...control} type="datetime-local" {...register('dueAt')} />}
        </Field>
      </div>
      <Field id="fu-note" label={t('crm.composer.followUpNote')} error={errors.note?.message}>
        {(control) => <Textarea {...control} rows={2} maxLength={300} placeholder={t('crm.composer.followUpPlaceholder')} {...register('note')} />}
      </Field>
      <FormError message={formError} />
      <div className="flex justify-end">
        <Button type="submit" loading={schedule.isPending}>
          {t('crm.composer.saveFollowUp')}
        </Button>
      </div>
    </form>
  );
}

export interface LeadComposerProps {
  lead: LeadDetail;
  tab: ComposerTab;
  onTabChange: (tab: ComposerTab) => void;
  canWhatsApp: boolean;
}

/** "Add to timeline": one place to write a note, log a call, send a WhatsApp message or plan the next follow-up. */
export const LeadComposer = forwardRef<HTMLDivElement, LeadComposerProps>(function LeadComposer({ lead, tab, onTabChange, canWhatsApp }, ref) {
  const { t } = useTranslation();
  const tabs: { value: ComposerTab; label: string }[] = [
    { value: 'note', label: t('crm.composer.tabNote') },
    { value: 'call', label: t('crm.composer.tabCall') },
    ...(canWhatsApp ? [{ value: 'whatsapp' as const, label: t('crm.composer.tabWhatsApp') }] : []),
    { value: 'follow-up', label: t('crm.composer.tabFollowUp') },
  ];
  return (
    <Card ref={ref} tabIndex={-1} aria-labelledby="composer-title" className="scroll-mt-4 space-y-3 p-4 focus-visible:outline-none">
      <h2 id="composer-title" className="text-base font-bold">
        {t('crm.composer.title')}
      </h2>
      <Tabs value={tab} onValueChange={(value) => onTabChange(tabs.find((item) => item.value === value)?.value ?? 'note')}>
        <TabsList aria-label={t('crm.composer.entryType')}>
          {tabs.map((item) => (
            <TabsTrigger key={item.value} value={item.value}>
              {item.label}
            </TabsTrigger>
          ))}
        </TabsList>
        <TabsContent value="note">
          <NoteTab leadId={lead.id} />
        </TabsContent>
        <TabsContent value="call">
          <CallTab leadId={lead.id} />
        </TabsContent>
        {canWhatsApp ? (
          <TabsContent value="whatsapp">
            <WhatsAppTab lead={lead} />
          </TabsContent>
        ) : null}
        <TabsContent value="follow-up">
          <FollowUpTab lead={lead} />
        </TabsContent>
      </Tabs>
    </Card>
  );
});
