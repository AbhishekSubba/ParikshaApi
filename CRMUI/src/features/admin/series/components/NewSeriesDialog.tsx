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
import { examPresets } from '@/config/exams';
import { newSeriesSchema, type NewSeriesForm } from '@/schemas/series.schema';
import type { AdminSeries } from '@/types';
import { Field } from '../../components/Field';
import { applyServerErrors } from '../../lib/serverErrors';
import { useCreateSeries } from '../../queries';

function NewForm({ onClose, onCreated }: { onClose: () => void; onCreated: (series: AdminSeries) => void }) {
  const { t } = useTranslation();
  const create = useCreateSeries();
  const [formError, setFormError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<NewSeriesForm>({
    resolver: zodResolver(newSeriesSchema),
    defaultValues: { name: '', exam: 'jee-main', price: 2999, mrp: 4500, validityMonths: 12 },
  });

  function submit(values: NewSeriesForm): void {
    setFormError(null);
    create.mutate(values, {
      onSuccess: (created) => {
        toast.success(t('admin.series.new.created', { name: created.name }));
        onCreated(created);
        onClose();
      },
      onError: (error) => {
        if (!applyServerErrors(error, setError, ['name', 'exam', 'price', 'mrp', 'validityMonths'])) setFormError(errorMessage(error));
        toast.error(t('admin.series.new.failed'));
      },
    });
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <Field id="new-series-name" label={t('admin.series.field.name')} error={errors.name?.message} hint={t('admin.series.new.nameHint')}>
        {(control) => <Input {...control} maxLength={90} {...register('name')} />}
      </Field>
      <Field id="new-series-exam" label={t('admin.series.field.exam')} error={errors.exam?.message}>
        {(control) => (
          <Select {...control} {...register('exam')}>
            {examPresets.map((preset) => (
              <option key={preset.id} value={preset.id}>
                {preset.name}
              </option>
            ))}
          </Select>
        )}
      </Field>
      <div className="grid gap-4 sm:grid-cols-3">
        <Field id="new-series-price" label={t('admin.series.field.price')} error={errors.price?.message}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={1} {...register('price', { valueAsNumber: true })} />}
        </Field>
        <Field id="new-series-mrp" label={t('admin.series.field.mrp')} error={errors.mrp?.message}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={1} {...register('mrp', { valueAsNumber: true })} />}
        </Field>
        <Field id="new-series-validity" label={t('admin.series.field.validity')} error={errors.validityMonths?.message}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={1} max={36} {...register('validityMonths', { valueAsNumber: true })} />}
        </Field>
      </div>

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
          {t('admin.series.new.create')}
        </Button>
      </DialogFooter>
    </form>
  );
}

export interface NewSeriesDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  onCreated: (series: AdminSeries) => void;
}

export function NewSeriesDialog({ open, onOpenChange, onCreated }: NewSeriesDialogProps) {
  const { t } = useTranslation();
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{t('admin.series.new.title')}</DialogTitle>
          <DialogDescription>{t('admin.series.new.hint')}</DialogDescription>
        </DialogHeader>
        {open ? <NewForm onClose={() => onOpenChange(false)} onCreated={onCreated} /> : null}
      </DialogContent>
    </Dialog>
  );
}
