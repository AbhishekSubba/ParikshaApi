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
import { couponSchema, type CouponForm } from '@/schemas/series.schema';
import type { AdminSeries, CreateCouponRequest } from '@/types';
import { Field } from '../../components/Field';
import { applyServerErrors } from '../../lib/serverErrors';
import { todayInIndia } from '../../lib/today';
import { useCreateCoupon } from '../../queries';

function CouponFormBody({ series, onClose }: { series: AdminSeries; onClose: () => void }) {
  const { t } = useTranslation();
  const create = useCreateCoupon(series.id);
  const [formError, setFormError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    watch,
    setError,
    formState: { errors },
  } = useForm<CouponForm>({
    resolver: zodResolver(couponSchema),
    defaultValues: { code: '', kind: 'percent', value: 10, endsOn: '' },
  });

  const kind = watch('kind');

  function submit(values: CouponForm): void {
    setFormError(null);
    const request: CreateCouponRequest = {
      code: values.code,
      kind: values.kind,
      value: values.value,
      ...(values.endsOn ? { endsOn: values.endsOn } : {}),
    };
    create.mutate(request, {
      onSuccess: () => {
        toast.success(t('admin.series.coupon.created', { code: values.code }));
        onClose();
      },
      onError: (error) => {
        if (!applyServerErrors(error, setError, ['code', 'value', 'endsOn'])) setFormError(errorMessage(error));
        toast.error(t('admin.series.coupon.failed'));
      },
    });
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <Field id="coupon-code" label={t('admin.series.coupon.code')} error={errors.code?.message} hint={t('admin.series.coupon.codeHint')}>
        {(control) => <Input {...control} maxLength={16} autoCapitalize="characters" autoComplete="off" className="uppercase" {...register('code')} />}
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field id="coupon-kind" label={t('admin.series.coupon.kind')}>
          {(control) => (
            <Select {...control} {...register('kind')}>
              <option value="percent">{t('admin.series.coupon.kindPercent')}</option>
              <option value="amount">{t('admin.series.coupon.kindAmount')}</option>
            </Select>
          )}
        </Field>
        <Field id="coupon-value" label={kind === 'percent' ? t('admin.series.coupon.valuePercent') : t('admin.series.coupon.valueAmount')} error={errors.value?.message}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={1} {...register('value', { valueAsNumber: true })} />}
        </Field>
      </div>
      <Field id="coupon-ends" label={t('admin.series.coupon.endsOn')} error={errors.endsOn?.message} hint={t('admin.series.coupon.endsHint')}>
        {(control) => <Input {...control} type="date" min={todayInIndia()} {...register('endsOn')} />}
      </Field>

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
          {t('admin.series.coupon.create')}
        </Button>
      </DialogFooter>
    </form>
  );
}

export interface NewCouponDialogProps {
  series: AdminSeries | null;
  onClose: () => void;
}

export function NewCouponDialog({ series, onClose }: NewCouponDialogProps) {
  const { t } = useTranslation();
  return (
    <Dialog open={series !== null} onOpenChange={(open) => (open ? undefined : onClose())}>
      <DialogContent>
        {series ? (
          <>
            <DialogHeader>
              <DialogTitle>{t('admin.series.coupon.title')}</DialogTitle>
              <DialogDescription>{series.name}</DialogDescription>
            </DialogHeader>
            <CouponFormBody key={series.id} series={series} onClose={onClose} />
          </>
        ) : null}
      </DialogContent>
    </Dialog>
  );
}
