import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Select } from '@/components/ui/select';
import { formatNumber } from '@/lib/format';
import { fromLocalInput } from '@/lib/ist';
import { campaignSchema, type CampaignForm } from '@/schemas/crm.schema';
import type { AudienceOption, CreateCampaignRequest, WhatsAppTemplate } from '@/types';
import { Field } from '../../admin/components/Field';
import { applyServerErrors } from '../../admin/lib/serverErrors';
import { useCreateCampaign } from '../queries';
import { audienceLabel } from './text';

export interface CampaignPreset {
  name: string;
  templateId: string;
  audience: string;
}

interface BodyProps {
  templates: WhatsAppTemplate[];
  audiences: AudienceOption[];
  preset: CampaignPreset | null;
  onClose: () => void;
}

const whenOptions = ['now', 'later', 'draft'] as const;

function CampaignFormBody({ templates, audiences, preset, onClose }: BodyProps) {
  const { t } = useTranslation();
  const create = useCreateCampaign();
  const [formError, setFormError] = useState<string | null>(null);
  const approved = templates.filter((template) => template.status === 'approved');

  const {
    register,
    handleSubmit,
    watch,
    setError,
    formState: { errors },
  } = useForm<CampaignForm>({
    resolver: zodResolver(campaignSchema),
    defaultValues: {
      name: preset?.name ?? '',
      templateId: preset?.templateId ?? '',
      audience: preset?.audience ?? '',
      when: 'now',
      scheduledAt: '',
    },
  });

  const when = watch('when');
  const chosen = audiences.find((audience) => audience.key === watch('audience'));

  function submit(values: CampaignForm): void {
    setFormError(null);
    const scheduledAt = values.when === 'later' ? fromLocalInput(values.scheduledAt) : null;
    const request: CreateCampaignRequest = {
      name: values.name,
      templateId: values.templateId,
      audience: values.audience,
      when: values.when,
      ...(scheduledAt ? { scheduledAt } : {}),
    };
    create.mutate(request, {
      onSuccess: (campaign) => {
        toast.success(t(`crm.campaign.done.${campaign.status}`, { name: campaign.name }));
        onClose();
      },
      onError: (error) => {
        if (!applyServerErrors(error, setError, ['name', 'templateId', 'audience', 'scheduledAt'])) setFormError(errorMessage(error));
        toast.error(t('crm.campaign.failed'));
      },
    });
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <Field id="campaign-name" label={t('crm.campaign.name')} error={errors.name?.message}>
        {(control) => <Input {...control} autoComplete="off" maxLength={80} {...register('name')} />}
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field id="campaign-template" label={t('crm.campaign.template')} error={errors.templateId?.message} hint={t('crm.campaign.templateHint')}>
          {(control) => (
            <Select {...control} {...register('templateId')}>
              <option value="">{t('crm.campaign.chooseTemplate')}</option>
              {approved.map((template) => (
                <option key={template.id} value={template.id}>
                  {template.name}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <Field id="campaign-audience" label={t('crm.campaign.audience')} error={errors.audience?.message}>
          {(control) => (
            <Select {...control} {...register('audience')}>
              <option value="">{t('crm.campaign.chooseAudience')}</option>
              {audiences.map((audience) => (
                <option key={audience.key} value={audience.key}>
                  {audienceLabel(t, audience.key, audience.name)} ({formatNumber(audience.recipients)})
                </option>
              ))}
            </Select>
          )}
        </Field>
      </div>
      {chosen ? (
        <p role="status" className="rounded-xl bg-muted p-3 text-sm">
          {t('crm.campaign.recipients', { count: chosen.recipients })}
          {chosen.skipped > 0 ? <span className="block text-muted-foreground">{t('crm.campaign.skipped', { count: chosen.skipped })}</span> : null}
        </p>
      ) : null}

      <fieldset className="space-y-1">
        <legend className="text-sm font-semibold">{t('crm.campaign.when')}</legend>
        <ul>
          {whenOptions.map((option) => (
            <li key={option}>
              <label className="flex min-h-11 cursor-pointer items-center gap-3 text-sm">
                <input type="radio" value={option} className="size-5 accent-[rgb(var(--primary))]" {...register('when')} />
                {t(`crm.campaign.whenOption.${option}`)}
              </label>
            </li>
          ))}
        </ul>
      </fieldset>
      {when === 'later' ? (
        <Field id="campaign-at" label={t('crm.campaign.scheduledAt')} error={errors.scheduledAt?.message}>
          {(control) => <Input {...control} type="datetime-local" {...register('scheduledAt')} />}
        </Field>
      ) : null}

      {formError ? (
        <p role="alert" className="rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
          {formError}
        </p>
      ) : null}

      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" onClick={onClose} disabled={create.isPending}>
          {t('common.cancel')}
        </Button>
        <Button type="submit" loading={create.isPending}>
          {t(`crm.campaign.submit.${when}`)}
        </Button>
      </DialogFooter>
    </form>
  );
}

export interface CampaignDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  templates: WhatsAppTemplate[];
  audiences: AudienceOption[];
  preset: CampaignPreset | null;
}

export function CampaignDialog({ open, onOpenChange, templates, audiences, preset }: CampaignDialogProps) {
  const { t } = useTranslation();
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-xl">
        <DialogHeader>
          <DialogTitle>{t('crm.campaign.title')}</DialogTitle>
          <DialogDescription>{t('crm.campaign.hint')}</DialogDescription>
        </DialogHeader>
        {open ? <CampaignFormBody templates={templates} audiences={audiences} preset={preset} onClose={() => onOpenChange(false)} /> : null}
      </DialogContent>
    </Dialog>
  );
}
