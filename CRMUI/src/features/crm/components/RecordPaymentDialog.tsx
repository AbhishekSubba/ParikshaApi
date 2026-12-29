import { useMemo, useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Select } from '@/components/ui/select';
import { paymentModes } from '@/config/crm';
import { formatINR } from '@/lib/format';
import { todayIst } from '@/lib/ist';
import { paymentSchema, type PaymentForm } from '@/schemas/crm.schema';
import type { FeePlan } from '@/types';
import { Field } from '../../admin/components/Field';
import { applyServerErrors } from '../../admin/lib/serverErrors';
import { useRecordPayment } from '../queries';

interface BodyProps {
  plan: FeePlan;
  onClose: () => void;
}

function PaymentFormBody({ plan, onClose }: BodyProps) {
  const { t } = useTranslation();
  const record = useRecordPayment(plan.studentId);
  const [formError, setFormError] = useState<string | null>(null);
  const today = todayIst();
  const schema = useMemo(() => paymentSchema(plan.balance, today), [plan.balance, today]);

  const {
    register,
    handleSubmit,
    watch,
    setError,
    formState: { errors },
  } = useForm<PaymentForm>({
    resolver: zodResolver(schema),
    defaultValues: { amount: plan.next ? Math.min(plan.next.amount, plan.balance) : plan.balance, mode: 'upi', paidOn: today, reference: '' },
  });

  const mode = watch('mode');
  const needsReference = mode === 'cheque' || mode === 'bank-transfer';

  function submit(values: PaymentForm): void {
    setFormError(null);
    record.mutate(values, {
      onSuccess: () => {
        toast.success(t('crm.fees.recorded', { amount: formatINR(values.amount), name: plan.studentName }));
        onClose();
      },
      onError: (error) => {
        if (!applyServerErrors(error, setError, ['amount', 'paidOn', 'reference'])) setFormError(errorMessage(error));
        toast.error(t('crm.fees.recordFailed'));
      },
    });
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <div className="grid gap-4 sm:grid-cols-2">
        <Field id="pay-amount" label={t('crm.fees.amount')} error={errors.amount?.message} hint={t('crm.fees.amountHint', { balance: formatINR(plan.balance) })}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={1} max={plan.balance} step={100} {...register('amount', { valueAsNumber: true })} />}
        </Field>
        <Field id="pay-mode" label={t('crm.fees.mode')} error={errors.mode?.message}>
          {(control) => (
            <Select {...control} {...register('mode')}>
              {paymentModes.map((item) => (
                <option key={item} value={item}>
                  {t(`crm.fees.modes.${item}`)}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <Field id="pay-date" label={t('crm.fees.paidOn')} error={errors.paidOn?.message}>
          {(control) => <Input {...control} type="date" max={today} {...register('paidOn')} />}
        </Field>
        <Field
          id="pay-reference"
          label={mode === 'cheque' ? t('crm.fees.chequeNo') : needsReference ? t('crm.fees.bankRef') : t('crm.fees.reference')}
          error={errors.reference?.message}
          hint={needsReference ? undefined : t('crm.fees.referenceHint')}
        >
          {(control) => <Input {...control} autoComplete="off" maxLength={60} {...register('reference')} />}
        </Field>
      </div>

      {formError ? (
        <p role="alert" className="rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
          {formError}
        </p>
      ) : null}

      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" onClick={onClose} disabled={record.isPending}>
          {t('common.cancel')}
        </Button>
        <Button type="submit" loading={record.isPending}>
          {t('crm.fees.record')}
        </Button>
      </DialogFooter>
    </form>
  );
}

export interface RecordPaymentDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  plan: FeePlan;
}

export function RecordPaymentDialog({ open, onOpenChange, plan }: RecordPaymentDialogProps) {
  const { t } = useTranslation();
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{t('crm.fees.recordTitle', { name: plan.studentName })}</DialogTitle>
          <DialogDescription>{t('crm.fees.recordHint', { balance: formatINR(plan.balance) })}</DialogDescription>
        </DialogHeader>
        {open ? <PaymentFormBody plan={plan} onClose={() => onOpenChange(false)} /> : null}
      </DialogContent>
    </Dialog>
  );
}
