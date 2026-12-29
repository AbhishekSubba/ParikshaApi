import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Textarea } from '@/components/ui/textarea';
import { lostReasons } from '@/config/crm';
import { lostSchema, type LostForm } from '@/schemas/crm.schema';
import type { Id } from '@/types';
import { Field } from '../../admin/components/Field';
import { applyServerErrors } from '../../admin/lib/serverErrors';
import { useMoveLead } from '../queries';

export interface LostLead {
  id: Id;
  name: string;
}

interface BodyProps {
  lead: LostLead;
  onClose: () => void;
}

function LostFormBody({ lead, onClose }: BodyProps) {
  const { t } = useTranslation();
  const move = useMoveLead();
  const [formError, setFormError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    watch,
    setError,
    formState: { errors },
  } = useForm<LostForm>({ resolver: zodResolver(lostSchema), defaultValues: { reason: 'not-interested', note: '' } });

  const reason = watch('reason');

  function submit(values: LostForm): void {
    setFormError(null);
    move.mutate(
      { id: lead.id, request: { stage: 'lost', lostReason: values.reason, ...(values.note ? { lostNote: values.note } : {}) } },
      {
        onSuccess: () => {
          toast.success(t('crm.lost.done', { name: lead.name }));
          onClose();
        },
        onError: (error) => {
          if (!applyServerErrors(error, setError, ['note'])) setFormError(errorMessage(error));
          toast.error(t('crm.lost.failed'));
        },
      },
    );
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <fieldset className="space-y-1">
        <legend className="text-sm font-semibold">{t('crm.lost.reason')}</legend>
        <ul>
          {lostReasons.map((item) => (
            <li key={item}>
              <label className="flex min-h-11 cursor-pointer items-center gap-3 text-sm">
                <input type="radio" value={item} className="size-5 accent-[rgb(var(--primary))]" {...register('reason')} />
                {t(`crm.lostReason.${item}`)}
              </label>
            </li>
          ))}
        </ul>
      </fieldset>

      <Field
        id="lost-note"
        label={reason === 'other' ? t('crm.lost.noteRequired') : t('crm.lost.note')}
        error={errors.note?.message}
        hint={t('crm.lost.noteHint')}
      >
        {(control) => <Textarea {...control} rows={3} maxLength={300} {...register('note')} />}
      </Field>

      {formError ? (
        <p role="alert" className="rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
          {formError}
        </p>
      ) : null}

      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" onClick={onClose} disabled={move.isPending}>
          {t('common.cancel')}
        </Button>
        <Button type="submit" variant="destructive" loading={move.isPending}>
          {t('crm.lost.submit')}
        </Button>
      </DialogFooter>
    </form>
  );
}

export interface LostReasonDialogProps {
  /** The lead being marked lost. The dialog is open while this is set. */
  lead: LostLead | null;
  onClose: () => void;
}

/** Asks why a lead was lost before it moves to the Lost column, so the reason is never forgotten. */
export function LostReasonDialog({ lead, onClose }: LostReasonDialogProps) {
  const { t } = useTranslation();
  return (
    <Dialog open={lead !== null} onOpenChange={(open) => (open ? undefined : onClose())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{t('crm.lost.title', { name: lead?.name ?? '' })}</DialogTitle>
          <DialogDescription>{t('crm.lost.hint')}</DialogDescription>
        </DialogHeader>
        {lead ? <LostFormBody lead={lead} onClose={onClose} /> : null}
      </DialogContent>
    </Dialog>
  );
}
