import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Select } from '@/components/ui/select';
import { getProgram, leadLevels, leadSources, programs, targetYearsFrom } from '@/config/crm';
import { todayIst } from '@/lib/ist';
import { leadSchema, type LeadForm } from '@/schemas/crm.schema';
import type { CreateLeadRequest } from '@/types';
import { Field } from '../../admin/components/Field';
import { applyServerErrors } from '../../admin/lib/serverErrors';
import { useCounsellors, useCreateLead } from '../queries';

interface BodyProps {
  /** The signed-in counsellor, who gets new leads by default. An admin chooses. */
  defaultCounsellorId: string;
  onClose: () => void;
}

function AddLeadFormBody({ defaultCounsellorId, onClose }: BodyProps) {
  const { t } = useTranslation();
  const create = useCreateLead();
  const counsellors = useCounsellors();
  const [formError, setFormError] = useState<string | null>(null);
  const years = targetYearsFrom(Number(todayIst().slice(0, 4)));
  const firstProgram = programs[0];

  const {
    register,
    handleSubmit,
    watch,
    setValue,
    setError,
    formState: { errors, dirtyFields },
  } = useForm<LeadForm>({
    resolver: zodResolver(leadSchema),
    defaultValues: {
      name: '',
      phone: '',
      email: '',
      city: '',
      parentName: '',
      programId: firstProgram?.id ?? 'jee-main',
      level: 'class-11',
      targetYear: years[0] ?? 0,
      source: 'instagram',
      referredBy: '',
      preferredBatch: '',
      counsellorId: defaultCounsellorId,
      courseFee: firstProgram?.defaultFee ?? 100000,
      whatsappOptIn: false,
      followUpAt: '',
    },
  });

  const programId = watch('programId');
  const source = watch('source');
  const program = getProgram(programId);

  function submit(values: LeadForm): void {
    setFormError(null);
    const request: CreateLeadRequest = {
      name: values.name,
      phone: values.phone.replace(/\D/g, '').slice(-10),
      email: values.email,
      city: values.city,
      parentName: values.parentName,
      programId: values.programId,
      level: values.level,
      targetYear: program.yearly ? values.targetYear : 0,
      source: values.source,
      referredBy: values.source === 'referral' ? values.referredBy : '',
      preferredBatch: values.preferredBatch,
      counsellorId: values.counsellorId,
      courseFee: values.courseFee,
      whatsappOptIn: values.whatsappOptIn,
      followUpAt: values.followUpAt,
    };
    create.mutate(request, {
      onSuccess: (lead) => {
        toast.success(t('crm.add.added', { name: lead.name }));
        onClose();
      },
      onError: (error) => {
        if (!applyServerErrors(error, setError, ['name', 'phone', 'email', 'courseFee', 'counsellorId', 'followUpAt'])) setFormError(errorMessage(error));
        toast.error(t('crm.add.failed'));
      },
    });
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <div className="grid gap-4 sm:grid-cols-2">
        <Field id="lead-name" label={t('crm.add.name')} error={errors.name?.message}>
          {(control) => <Input {...control} autoComplete="off" {...register('name')} />}
        </Field>
        <Field id="lead-phone" label={t('crm.add.phone')} error={errors.phone?.message} hint={t('crm.add.phoneHint')}>
          {(control) => <Input {...control} type="tel" inputMode="numeric" maxLength={14} autoComplete="off" {...register('phone')} />}
        </Field>
        <Field id="lead-email" label={t('crm.add.email')} error={errors.email?.message}>
          {(control) => <Input {...control} type="email" inputMode="email" autoComplete="off" {...register('email')} />}
        </Field>
        <Field id="lead-city" label={t('crm.add.city')} error={errors.city?.message}>
          {(control) => <Input {...control} autoComplete="off" {...register('city')} />}
        </Field>
        <Field id="lead-parent" label={t('crm.add.parent')} error={errors.parentName?.message} className="space-y-1.5 sm:col-span-2">
          {(control) => <Input {...control} autoComplete="off" {...register('parentName')} />}
        </Field>
      </div>

      <div className="grid gap-4 sm:grid-cols-2">
        <Field id="lead-program" label={t('crm.add.program')} error={errors.programId?.message}>
          {(control) => (
            <Select
              {...control}
              {...register('programId', {
                onChange: (event: { target: { value: string } }) => {
                  // The fee follows the exam until a counsellor types a fee of their own.
                  const next = programs.find((item) => item.id === event.target.value);
                  if (next && !dirtyFields.courseFee) setValue('courseFee', next.defaultFee);
                },
              })}
            >
              {programs.map((item) => (
                <option key={item.id} value={item.id}>
                  {item.label}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <Field id="lead-level" label={t('crm.add.level')} error={errors.level?.message}>
          {(control) => (
            <Select {...control} {...register('level')}>
              {leadLevels.map((level) => (
                <option key={level} value={level}>
                  {t(`crm.level.${level}`)}
                </option>
              ))}
            </Select>
          )}
        </Field>
        {program.yearly ? (
          <Field id="lead-year" label={t('crm.add.year')} error={errors.targetYear?.message}>
            {(control) => (
              <Select {...control} {...register('targetYear', { valueAsNumber: true })}>
                {years.map((year) => (
                  <option key={year} value={year}>
                    {year}
                  </option>
                ))}
              </Select>
            )}
          </Field>
        ) : null}
        <Field id="lead-fee" label={t('crm.add.fee')} error={errors.courseFee?.message} hint={t('crm.add.feeHint')}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={1000} step={500} {...register('courseFee', { valueAsNumber: true })} />}
        </Field>
      </div>

      <div className="grid gap-4 sm:grid-cols-2">
        <Field id="lead-source" label={t('crm.add.source')} error={errors.source?.message}>
          {(control) => (
            <Select {...control} {...register('source')}>
              {leadSources.map((item) => (
                <option key={item} value={item}>
                  {t(`crm.source.${item}`)}
                </option>
              ))}
            </Select>
          )}
        </Field>
        {source === 'referral' ? (
          <Field id="lead-referred" label={t('crm.add.referredBy')} error={errors.referredBy?.message}>
            {(control) => <Input {...control} autoComplete="off" {...register('referredBy')} />}
          </Field>
        ) : null}
        <Field id="lead-batch" label={t('crm.add.preferredBatch')} error={errors.preferredBatch?.message} hint={t('crm.add.preferredBatchHint')}>
          {(control) => <Input {...control} autoComplete="off" {...register('preferredBatch')} />}
        </Field>
        <Field id="lead-counsellor" label={t('crm.add.counsellor')} error={errors.counsellorId?.message}>
          {(control) => (
            <Select {...control} {...register('counsellorId')} disabled={counsellors.isPending}>
              <option value="">{t('crm.add.chooseCounsellor')}</option>
              {(counsellors.data ?? []).map((person) => (
                <option key={person.id} value={person.id}>
                  {person.name}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <Field id="lead-follow-up" label={t('crm.add.followUp')} error={errors.followUpAt?.message} hint={t('crm.add.followUpHint')} className="space-y-1.5 sm:col-span-2">
          {(control) => <Input {...control} type="datetime-local" {...register('followUpAt')} />}
        </Field>
      </div>

      <label className="flex min-h-11 cursor-pointer items-start gap-3 text-sm">
        <Checkbox className="mt-0.5" {...register('whatsappOptIn')} />
        <span>
          <span className="block font-semibold">{t('crm.add.consent')}</span>
          <span className="block text-xs text-muted-foreground">{t('crm.add.consentHint')}</span>
        </span>
      </label>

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
          {t('crm.add.submit')}
        </Button>
      </DialogFooter>
    </form>
  );
}

export interface AddLeadDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  defaultCounsellorId: string;
}

export function AddLeadDialog({ open, onOpenChange, defaultCounsellorId }: AddLeadDialogProps) {
  const { t } = useTranslation();
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-2xl">
        <DialogHeader>
          <DialogTitle>{t('crm.add.title')}</DialogTitle>
          <DialogDescription>{t('crm.add.hint')}</DialogDescription>
        </DialogHeader>
        {open ? <AddLeadFormBody defaultCounsellorId={defaultCounsellorId} onClose={() => onOpenChange(false)} /> : null}
      </DialogContent>
    </Dialog>
  );
}
