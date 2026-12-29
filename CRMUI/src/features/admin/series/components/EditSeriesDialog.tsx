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
import { Textarea } from '@/components/ui/textarea';
import { seriesEditSchema, type SeriesEditForm } from '@/schemas/series.schema';
import type { AdminSeries, SeriesStatus } from '@/types';
import { Field } from '../../components/Field';
import { applyServerErrors } from '../../lib/serverErrors';
import { useUpdateSeries } from '../../queries';

const statuses: SeriesStatus[] = ['draft', 'published', 'archived'];

function EditForm({ series, onClose }: { series: AdminSeries; onClose: () => void }) {
  const { t } = useTranslation();
  const update = useUpdateSeries(series.id);
  const [formError, setFormError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<SeriesEditForm>({
    resolver: zodResolver(seriesEditSchema),
    defaultValues: { name: series.name, tagline: series.tagline, status: series.status },
  });

  function submit(values: SeriesEditForm): void {
    setFormError(null);
    update.mutate(values, {
      onSuccess: () => {
        toast.success(t('admin.series.edit.saved', { name: values.name }));
        onClose();
      },
      onError: (error) => {
        if (!applyServerErrors(error, setError, ['name', 'tagline', 'status'])) setFormError(errorMessage(error));
        toast.error(t('admin.series.edit.failed'));
      },
    });
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <Field id="series-name" label={t('admin.series.field.name')} error={errors.name?.message}>
        {(control) => <Input {...control} maxLength={90} {...register('name')} />}
      </Field>
      <Field id="series-tagline" label={t('admin.series.field.tagline')} error={errors.tagline?.message} hint={t('admin.series.field.taglineHint')}>
        {(control) => <Textarea {...control} rows={3} maxLength={150} {...register('tagline')} />}
      </Field>
      <Field id="series-status" label={t('admin.series.field.status')} error={errors.status?.message} hint={t('admin.series.field.statusHint')}>
        {(control) => (
          <Select {...control} {...register('status')}>
            {statuses.map((status) => (
              <option key={status} value={status}>
                {t(`admin.series.status.${status}`)}
              </option>
            ))}
          </Select>
        )}
      </Field>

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
          {t('admin.series.edit.save')}
        </Button>
      </DialogFooter>
    </form>
  );
}

export interface EditSeriesDialogProps {
  series: AdminSeries | null;
  onClose: () => void;
}

export function EditSeriesDialog({ series, onClose }: EditSeriesDialogProps) {
  const { t } = useTranslation();
  return (
    <Dialog open={series !== null} onOpenChange={(open) => (open ? undefined : onClose())}>
      <DialogContent>
        {series ? (
          <>
            <DialogHeader>
              <DialogTitle>{t('admin.series.edit.title')}</DialogTitle>
              <DialogDescription>{t('admin.series.edit.hint')}</DialogDescription>
            </DialogHeader>
            <EditForm key={series.id} series={series} onClose={onClose} />
          </>
        ) : null}
      </DialogContent>
    </Dialog>
  );
}
