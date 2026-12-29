import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { formatINR } from '@/lib/format';
import { discountPercent } from '@/lib/pricing';
import { pricingSchema, type PricingForm } from '@/schemas/series.schema';
import type { AdminSeries } from '@/types';
import { Field } from '../../components/Field';
import { applyServerErrors } from '../../lib/serverErrors';
import { useUpdatePricing } from '../../queries';

function PricingFormBody({ series, onClose }: { series: AdminSeries; onClose: () => void }) {
  const { t } = useTranslation();
  const update = useUpdatePricing(series.id);
  const [formError, setFormError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    watch,
    setError,
    formState: { errors },
  } = useForm<PricingForm>({
    resolver: zodResolver(pricingSchema),
    defaultValues: { price: series.price, mrp: series.mrp, validityMonths: series.validityMonths, freeTestCount: series.freeTestCount },
  });

  const price = watch('price');
  const mrp = watch('mrp');
  const discount = Number.isFinite(price) && Number.isFinite(mrp) ? discountPercent(mrp, price) : 0;

  function submit(values: PricingForm): void {
    setFormError(null);
    update.mutate(values, {
      onSuccess: () => {
        toast.success(t('admin.series.pricing.saved', { name: series.name }));
        onClose();
      },
      onError: (error) => {
        if (!applyServerErrors(error, setError, ['price', 'mrp', 'validityMonths', 'freeTestCount'])) setFormError(errorMessage(error));
        toast.error(t('admin.series.pricing.failed'));
      },
    });
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <div className="grid gap-4 sm:grid-cols-2">
        <Field id="pricing-price" label={t('admin.series.field.price')} error={errors.price?.message} hint={t('admin.series.field.priceHint')}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={1} {...register('price', { valueAsNumber: true })} />}
        </Field>
        <Field id="pricing-mrp" label={t('admin.series.field.mrp')} error={errors.mrp?.message} hint={t('admin.series.field.mrpHint')}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={1} {...register('mrp', { valueAsNumber: true })} />}
        </Field>
        <Field id="pricing-validity" label={t('admin.series.field.validity')} error={errors.validityMonths?.message}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={1} max={36} {...register('validityMonths', { valueAsNumber: true })} />}
        </Field>
        <Field id="pricing-free" label={t('admin.series.field.freeTests')} error={errors.freeTestCount?.message} hint={t('admin.series.field.freeTestsHint')}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={0} max={50} {...register('freeTestCount', { valueAsNumber: true })} />}
        </Field>
      </div>

      <p className="rounded-xl bg-muted p-3 text-sm" aria-live="polite">
        {discount > 0 ? t('admin.series.pricing.discount', { percent: discount, price: formatINR(price), mrp: formatINR(mrp) }) : t('admin.series.pricing.noDiscount')}
      </p>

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
          {t('admin.series.pricing.save')}
        </Button>
      </DialogFooter>
    </form>
  );
}

export interface PricingDialogProps {
  /** The series being priced. The dialog is open while this is set. */
  series: AdminSeries | null;
  onClose: () => void;
}

export function PricingDialog({ series, onClose }: PricingDialogProps) {
  const { t } = useTranslation();
  return (
    <Dialog open={series !== null} onOpenChange={(open) => (open ? undefined : onClose())}>
      <DialogContent>
        {series ? (
          <>
            <DialogHeader>
              <DialogTitle>{t('admin.series.pricing.title')}</DialogTitle>
              <DialogDescription>{series.name}</DialogDescription>
            </DialogHeader>
            <PricingFormBody key={series.id} series={series} onClose={onClose} />
          </>
        ) : null}
      </DialogContent>
    </Dialog>
  );
}
