import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { Mail } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Select } from '@/components/ui/select';
import { studentSchema, type StudentForm } from '@/schemas/people.schema';
import type { AddStudentRequest, Batch, SeriesOption } from '@/types';
import { Field } from '../../components/Field';
import { applyServerErrors } from '../../lib/serverErrors';
import { useAddStudent } from '../../queries';

interface BodyProps {
  batches: Batch[];
  series: SeriesOption[];
  onClose: () => void;
}

function AddStudentFormBody({ batches, series, onClose }: BodyProps) {
  const { t } = useTranslation();
  const add = useAddStudent();
  const [formError, setFormError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    watch,
    setValue,
    setError,
    formState: { errors },
  } = useForm<StudentForm>({
    resolver: zodResolver(studentSchema),
    defaultValues: { name: '', email: '', phone: '', city: '', batchId: '', seriesIds: [] },
  });

  const seriesIds = watch('seriesIds');

  function toggleSeries(id: string): void {
    setValue('seriesIds', seriesIds.includes(id) ? seriesIds.filter((item) => item !== id) : [...seriesIds, id], { shouldDirty: true });
  }

  function submit(values: StudentForm): void {
    setFormError(null);
    const request: AddStudentRequest = {
      name: values.name,
      email: values.email,
      batchId: values.batchId === '' ? null : values.batchId,
      seriesIds: values.seriesIds,
      ...(values.phone ? { phone: values.phone } : {}),
      ...(values.city ? { city: values.city } : {}),
    };
    add.mutate(request, {
      onSuccess: (student) => {
        toast.success(t('admin.students.add.added', { name: student.name, email: student.email }));
        onClose();
      },
      onError: (error) => {
        if (!applyServerErrors(error, setError, ['name', 'email', 'phone', 'city', 'batchId'])) setFormError(errorMessage(error));
        toast.error(t('admin.students.add.failed'));
      },
    });
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <Field id="student-name" label={t('admin.students.add.name')} error={errors.name?.message}>
        {(control) => <Input {...control} autoComplete="off" {...register('name')} />}
      </Field>
      <Field id="student-email" label={t('admin.students.add.email')} error={errors.email?.message} hint={t('admin.students.add.emailHint')}>
        {(control) => <Input {...control} type="email" inputMode="email" autoComplete="off" placeholder="name@gmail.com" {...register('email')} />}
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field id="student-phone" label={t('admin.students.add.phone')} error={errors.phone?.message}>
          {(control) => <Input {...control} type="tel" inputMode="numeric" maxLength={10} autoComplete="off" {...register('phone')} />}
        </Field>
        <Field id="student-city" label={t('admin.students.add.city')} error={errors.city?.message}>
          {(control) => <Input {...control} autoComplete="off" {...register('city')} />}
        </Field>
      </div>
      <Field id="student-batch" label={t('admin.students.add.batch')} error={errors.batchId?.message} hint={t('admin.students.add.batchHint')}>
        {(control) => (
          <Select {...control} {...register('batchId')}>
            <option value="">{t('admin.students.add.noBatch')}</option>
            {batches.map((batch) => (
              <option key={batch.id} value={batch.id} disabled={batch.seatsFilled >= batch.seats}>
                {batch.seatsFilled >= batch.seats ? t('admin.students.add.batchFull', { name: batch.name }) : batch.name}
              </option>
            ))}
          </Select>
        )}
      </Field>

      <fieldset className="space-y-1">
        <legend className="text-sm font-semibold">{t('admin.students.add.series')}</legend>
        <ul>
          {series.map((option) => (
            <li key={option.id}>
              <label className="flex min-h-11 cursor-pointer items-center gap-3 text-sm">
                <Checkbox checked={seriesIds.includes(option.id)} onChange={() => toggleSeries(option.id)} />
                {option.name}
              </label>
            </li>
          ))}
        </ul>
      </fieldset>

      <p className="flex items-start gap-2 rounded-xl bg-primary-soft p-3 text-sm text-primary-text">
        <Mail className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
        {t('admin.students.add.note')}
      </p>

      {formError ? (
        <p role="alert" className="rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
          {formError}
        </p>
      ) : null}

      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" onClick={onClose} disabled={add.isPending}>
          {t('common.cancel')}
        </Button>
        <Button type="submit" loading={add.isPending}>
          {t('admin.students.add.submit')}
        </Button>
      </DialogFooter>
    </form>
  );
}

export interface AddStudentDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  batches: Batch[];
  series: SeriesOption[];
}

export function AddStudentDialog({ open, onOpenChange, batches, series }: AddStudentDialogProps) {
  const { t } = useTranslation();
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{t('admin.students.add.title')}</DialogTitle>
          <DialogDescription>{t('admin.students.add.hint')}</DialogDescription>
        </DialogHeader>
        {open ? <AddStudentFormBody batches={batches} series={series} onClose={() => onOpenChange(false)} /> : null}
      </DialogContent>
    </Dialog>
  );
}
