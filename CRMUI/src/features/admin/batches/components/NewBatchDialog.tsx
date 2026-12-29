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
import { examFamilies, getExamPreset } from '@/config/exams';
import { batchSchema, type BatchForm } from '@/schemas/people.schema';
import type { Batch, ExamFamily, SeriesOption } from '@/types';
import { Field } from '../../components/Field';
import { applyServerErrors } from '../../lib/serverErrors';
import { useCreateBatch } from '../../queries';

interface BodyProps {
  series: SeriesOption[];
  onClose: () => void;
  onCreated: (batch: Batch) => void;
}

function NewBatchFormBody({ series, onClose, onCreated }: BodyProps) {
  const { t } = useTranslation();
  const create = useCreateBatch();
  const [formError, setFormError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    watch,
    setValue,
    setError,
    formState: { errors },
  } = useForm<BatchForm>({
    resolver: zodResolver(batchSchema),
    defaultValues: { name: '', exam: 'jee', schedule: '', startsOn: '', teacherName: '', seats: 60, feePerStudent: 110000, seriesIds: [] },
  });

  const exam = watch('exam');
  const seriesIds = watch('seriesIds');
  const offered = series.filter((option) => getExamPreset(option.exam).family === exam);
  const examField = register('exam');

  function toggleSeries(id: string): void {
    setValue('seriesIds', seriesIds.includes(id) ? seriesIds.filter((item) => item !== id) : [...seriesIds, id], { shouldDirty: true });
  }

  function submit(values: BatchForm): void {
    setFormError(null);
    create.mutate(values, {
      onSuccess: (batch) => {
        toast.success(t('admin.batches.new.created', { name: batch.name }));
        onCreated(batch);
        onClose();
      },
      onError: (error) => {
        if (!applyServerErrors(error, setError, ['name', 'schedule', 'startsOn', 'teacherName', 'seats', 'feePerStudent'])) setFormError(errorMessage(error));
        toast.error(t('admin.batches.new.failed'));
      },
    });
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <Field id="batch-name" label={t('admin.batches.field.name')} error={errors.name?.message} hint={t('admin.batches.field.nameHint')}>
        {(control) => <Input {...control} maxLength={70} autoComplete="off" {...register('name')} />}
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field id="batch-exam" label={t('admin.questions.exam')} error={errors.exam?.message}>
          {(control) => (
            <Select
              {...control}
              {...examField}
              onChange={(event) => {
                void examField.onChange(event);
                // Series belong to one exam, so the ticked ones no longer apply.
                setValue('seriesIds', []);
              }}
            >
              {examFamilies.map((family: ExamFamily) => (
                <option key={family} value={family}>
                  {t(`exam.family.${family}`)}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <Field id="batch-start" label={t('admin.batches.field.startsOn')} error={errors.startsOn?.message}>
          {(control) => <Input {...control} type="date" {...register('startsOn')} />}
        </Field>
      </div>
      <Field id="batch-schedule" label={t('admin.batches.field.schedule')} error={errors.schedule?.message} hint={t('admin.batches.field.scheduleHint')}>
        {(control) => <Input {...control} maxLength={90} autoComplete="off" {...register('schedule')} />}
      </Field>
      <Field id="batch-teacher" label={t('admin.batches.field.teacher')} error={errors.teacherName?.message}>
        {(control) => <Input {...control} autoComplete="off" {...register('teacherName')} />}
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field id="batch-seats" label={t('admin.batches.field.seats')} error={errors.seats?.message}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={1} max={500} {...register('seats', { valueAsNumber: true })} />}
        </Field>
        <Field id="batch-fee" label={t('admin.batches.field.fee')} error={errors.feePerStudent?.message}>
          {(control) => <Input {...control} type="number" inputMode="numeric" min={0} step={1000} {...register('feePerStudent', { valueAsNumber: true })} />}
        </Field>
      </div>

      <fieldset className="space-y-1">
        <legend className="text-sm font-semibold">{t('admin.batches.field.series')}</legend>
        {offered.length === 0 ? (
          <p className="text-sm text-muted-foreground">{t('admin.batches.field.noSeries')}</p>
        ) : (
          <ul>
            {offered.map((option) => (
              <li key={option.id}>
                <label className="flex min-h-11 cursor-pointer items-center gap-3 text-sm">
                  <Checkbox checked={seriesIds.includes(option.id)} onChange={() => toggleSeries(option.id)} />
                  {option.name}
                </label>
              </li>
            ))}
          </ul>
        )}
      </fieldset>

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
          {t('admin.batches.new.submit')}
        </Button>
      </DialogFooter>
    </form>
  );
}

export interface NewBatchDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  series: SeriesOption[];
  onCreated: (batch: Batch) => void;
}

export function NewBatchDialog({ open, onOpenChange, series, onCreated }: NewBatchDialogProps) {
  const { t } = useTranslation();
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{t('admin.batches.new.title')}</DialogTitle>
          <DialogDescription>{t('admin.batches.new.hint')}</DialogDescription>
        </DialogHeader>
        {open ? <NewBatchFormBody series={series} onClose={() => onOpenChange(false)} onCreated={onCreated} /> : null}
      </DialogContent>
    </Dialog>
  );
}
