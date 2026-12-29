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
import { MAX_QUOTE_INSTALMENTS, MAX_SCHOLARSHIP_PERCENT } from '@/config/crm';
import { formatINR } from '@/lib/format';
import { todayIst } from '@/lib/ist';
import { payableFee, quoteSchedule } from '@/lib/quote';
import { quoteSchema, type QuoteForm } from '@/schemas/crm.schema';
import type { FeeQuote, Id } from '@/types';
import { Field } from '../../admin/components/Field';
import { applyServerErrors } from '../../admin/lib/serverErrors';
import { useUpdateQuote } from '../queries';
import { scheduleText } from './text';

interface BodyProps {
  leadId: Id;
  quote: FeeQuote;
  onClose: () => void;
}

const scholarshipSteps = Array.from({ length: MAX_SCHOLARSHIP_PERCENT / 5 + 1 }, (_, index) => index * 5);
const instalmentOptions = Array.from({ length: MAX_QUOTE_INSTALMENTS }, (_, index) => index + 1);

function QuoteFormBody({ leadId, quote, onClose }: BodyProps) {
  const { t } = useTranslation();
  const update = useUpdateQuote(leadId);
  const [formError, setFormError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    watch,
    setError,
    formState: { errors },
  } = useForm<QuoteForm>({
    resolver: zodResolver(quoteSchema),
    defaultValues: {
      courseFee: quote.courseFee,
      scholarshipPercent: quote.scholarshipPercent,
      instalmentCount: quote.instalmentCount,
      admissionPayment: quote.admissionPayment,
    },
  });

  const values = watch();
  const payable = payableFee(values.courseFee, values.scholarshipPercent);
  const valid = [values.courseFee, values.scholarshipPercent, values.instalmentCount, values.admissionPayment].every((number) => Number.isFinite(number));
  const preview = valid ? quoteSchedule(payable, values.admissionPayment, values.instalmentCount, todayIst()) : [];

  function submit(form: QuoteForm): void {
    setFormError(null);
    const total = payableFee(form.courseFee, form.scholarshipPercent);
    update.mutate(
      {
        courseFee: form.courseFee,
        scholarshipPercent: form.scholarshipPercent,
        instalmentCount: form.instalmentCount,
        admissionPayment: form.instalmentCount <= 1 ? total : form.admissionPayment,
      },
      {
        onSuccess: () => {
          toast.success(t('crm.quote.saved'));
          onClose();
        },
        onError: (error) => {
          if (!applyServerErrors(error, setError, ['courseFee', 'scholarshipPercent', 'instalmentCount', 'admissionPayment'])) setFormError(errorMessage(error));
          toast.error(t('crm.quote.failed'));
        },
      },
    );
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <div className="grid gap-4 sm:grid-cols-2">
        <Field id="quote-fee" label={t('crm.quote.courseFee')} error={errors.courseFee?.message}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={1000} step={500} {...register('courseFee', { valueAsNumber: true })} />}
        </Field>
        <Field id="quote-scholarship" label={t('crm.quote.scholarship')} error={errors.scholarshipPercent?.message} hint={t('crm.quote.scholarshipHint', { max: MAX_SCHOLARSHIP_PERCENT })}>
          {(control) => (
            <Select {...control} {...register('scholarshipPercent', { valueAsNumber: true })}>
              {scholarshipSteps.map((step) => (
                <option key={step} value={step}>
                  {step}%
                </option>
              ))}
            </Select>
          )}
        </Field>
        <Field id="quote-count" label={t('crm.quote.instalments')} error={errors.instalmentCount?.message}>
          {(control) => (
            <Select {...control} {...register('instalmentCount', { valueAsNumber: true })}>
              {instalmentOptions.map((count) => (
                <option key={count} value={count}>
                  {count === 1 ? t('crm.quote.oneShot') : t('crm.quote.nParts', { count })}
                </option>
              ))}
            </Select>
          )}
        </Field>
        {values.instalmentCount > 1 ? (
          <Field id="quote-admission" label={t('crm.quote.admission')} error={errors.admissionPayment?.message} hint={t('crm.quote.admissionHint')}>
            {(control) => <Input {...control} type="number" inputMode="numeric" min={500} step={500} {...register('admissionPayment', { valueAsNumber: true })} />}
          </Field>
        ) : null}
      </div>

      <div role="status" className="rounded-xl bg-muted p-3 text-sm">
        <p className="flex items-center justify-between font-semibold">
          <span>{t('crm.quote.payable')}</span>
          <span className="tabular">{valid ? formatINR(payable) : '–'}</span>
        </p>
        {preview.length > 0 ? <p className="mt-1 text-muted-foreground">{scheduleText(t, preview)}</p> : null}
      </div>

      {formError ? (
        <p role="alert" className="rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
          {formError}
        </p>
      ) : null}

      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" onClick={onClose} disabled={update.isPending}>
          {t('common.cancel')}
        </Button>
        <Button type="submit" loading={update.isPending}>
          {t('crm.quote.save')}
        </Button>
      </DialogFooter>
    </form>
  );
}

export interface QuoteDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  leadId: Id;
  quote: FeeQuote;
}

export function QuoteDialog({ open, onOpenChange, leadId, quote }: QuoteDialogProps) {
  const { t } = useTranslation();
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{t('crm.quote.editTitle')}</DialogTitle>
          <DialogDescription>{t('crm.quote.editHint')}</DialogDescription>
        </DialogHeader>
        {open ? <QuoteFormBody leadId={leadId} quote={quote} onClose={() => onOpenChange(false)} /> : null}
      </DialogContent>
    </Dialog>
  );
}
