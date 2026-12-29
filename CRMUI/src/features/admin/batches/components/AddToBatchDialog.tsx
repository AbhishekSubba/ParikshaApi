import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Textarea } from '@/components/ui/textarea';
import { addToBatchSchema, parseEmails, type AddToBatchForm } from '@/schemas/people.schema';
import type { AddStudentsToBatchResult, BatchDetail } from '@/types';
import { Field } from '../../components/Field';
import { useAddStudentsToBatch } from '../../queries';

function AddToBatchFormBody({ batch, onClose, onDone }: { batch: BatchDetail; onClose: () => void; onDone: (result: AddStudentsToBatchResult) => void }) {
  const { t } = useTranslation();
  const add = useAddStudentsToBatch(batch.id);
  const [formError, setFormError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<AddToBatchForm>({ resolver: zodResolver(addToBatchSchema), defaultValues: { emails: '' } });

  function submit(values: AddToBatchForm): void {
    setFormError(null);
    add.mutate(
      { emails: parseEmails(values.emails) },
      {
        onSuccess: (result) => {
          if (result.added > 0) toast.success(t('admin.batches.addStudents.added', { count: result.added, batch: batch.name }));
          onDone(result);
        },
        onError: (error) => {
          setFormError(errorMessage(error));
          toast.error(t('admin.batches.addStudents.failed'));
        },
      },
    );
  }

  const seatsLeft = Math.max(0, batch.seats - batch.seatsFilled);

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <Field id="batch-emails" label={t('admin.batches.addStudents.label')} error={errors.emails?.message} hint={t('admin.batches.addStudents.hint', { count: seatsLeft })}>
        {(control) => <Textarea {...control} rows={6} spellCheck={false} autoComplete="off" placeholder={'aarav.sharma27@gmail.com\ndiya.patel.neet@gmail.com'} {...register('emails')} />}
      </Field>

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
          {t('admin.batches.addStudents.submit')}
        </Button>
      </DialogFooter>
    </form>
  );
}

function Outcome({ batch, result, onClose }: { batch: BatchDetail; result: AddStudentsToBatchResult; onClose: () => void }) {
  const { t } = useTranslation();
  return (
    <div className="space-y-4">
      <p role="status" className="text-sm font-semibold">
        {t('admin.batches.addStudents.added', { count: result.added, batch: batch.name })}
      </p>
      {result.alreadyInBatch.length > 0 ? (
        <div className="space-y-1">
          <p className="text-sm font-semibold">{t('admin.batches.addStudents.already', { count: result.alreadyInBatch.length })}</p>
          <ul className="list-disc space-y-0.5 pl-5 text-sm text-muted-foreground">
            {result.alreadyInBatch.map((email) => (
              <li key={email} className="break-all">
                {email}
              </li>
            ))}
          </ul>
        </div>
      ) : null}
      {result.notFound.length > 0 ? (
        <div className="space-y-1">
          <p className="text-sm font-semibold">{t('admin.batches.addStudents.notFound', { count: result.notFound.length })}</p>
          <ul className="list-disc space-y-0.5 pl-5 text-sm text-muted-foreground">
            {result.notFound.map((email) => (
              <li key={email} className="break-all">
                {email}
              </li>
            ))}
          </ul>
          <p className="text-sm text-muted-foreground">{t('admin.batches.addStudents.notFoundHelp')}</p>
        </div>
      ) : null}
      <DialogFooter>
        <Button onClick={onClose}>{t('admin.questions.addToTest.done')}</Button>
      </DialogFooter>
    </div>
  );
}

export interface AddToBatchDialogProps {
  /** The batch to add students to. The dialog is open while this is set. */
  batch: BatchDetail | null;
  onClose: () => void;
}

export function AddToBatchDialog({ batch, onClose }: AddToBatchDialogProps) {
  const { t } = useTranslation();
  const [result, setResult] = useState<AddStudentsToBatchResult | null>(null);

  function close(): void {
    setResult(null);
    onClose();
  }

  return (
    <Dialog open={batch !== null} onOpenChange={(open) => (open ? undefined : close())}>
      <DialogContent>
        {batch ? (
          <>
            <DialogHeader>
              <DialogTitle>{t('admin.batches.addStudents.title')}</DialogTitle>
              <DialogDescription>{batch.name}</DialogDescription>
            </DialogHeader>
            {result ? <Outcome batch={batch} result={result} onClose={close} /> : <AddToBatchFormBody key={batch.id} batch={batch} onClose={close} onDone={setResult} />}
          </>
        ) : null}
      </DialogContent>
    </Dialog>
  );
}
