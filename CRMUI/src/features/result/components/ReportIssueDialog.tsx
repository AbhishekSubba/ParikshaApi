import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { Textarea } from '@/components/ui/textarea';
import { errorMessage } from '@/api/errors';
import { reportCategories, reportIssueSchema, type ReportIssueForm } from '@/schemas/report.schema';
import type { ReviewQuestion } from '@/types';
import { useReportIssue } from '../queries';

const NOTE_LIMIT = 500;

interface ReportFormProps {
  attemptId: string;
  question: ReviewQuestion;
  onDone: () => void;
}

function ReportForm({ attemptId, question, onDone }: ReportFormProps) {
  const { t } = useTranslation();
  const report = useReportIssue(attemptId);
  const [formError, setFormError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    watch,
    formState: { errors },
  } = useForm<ReportIssueForm>({
    resolver: zodResolver(reportIssueSchema),
    defaultValues: { category: 'wrong-key', note: '' },
  });

  const noteLength = watch('note').length;
  const noteMessage = errors.note?.message;

  function submit(values: ReportIssueForm): void {
    setFormError(null);
    report.mutate(
      { questionId: question.id, category: values.category, note: values.note.trim() },
      {
        onSuccess: () => {
          toast.success(t('result.report.sent'));
          onDone();
        },
        onError: (error) => {
          setFormError(errorMessage(error));
          toast.error(t('result.report.failed'));
        },
      },
    );
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <div className="space-y-1.5">
        <Label htmlFor="report-category">{t('result.report.categoryLabel')}</Label>
        <Select id="report-category" {...register('category')}>
          {reportCategories.map((category) => (
            <option key={category} value={category}>
              {t(`result.report.category.${category}`)}
            </option>
          ))}
        </Select>
      </div>

      <div className="space-y-1.5">
        <Label htmlFor="report-note">{t('result.report.noteLabel')}</Label>
        <Textarea
          id="report-note"
          rows={4}
          maxLength={NOTE_LIMIT + 50}
          placeholder={t('result.report.notePlaceholder')}
          invalid={Boolean(noteMessage)}
          aria-describedby={noteMessage ? 'report-note-error' : 'report-note-count'}
          {...register('note')}
        />
        <div className="flex items-start justify-between gap-3 text-xs">
          {noteMessage ? (
            <p id="report-note-error" role="alert" className="font-semibold text-destructive-text">
              {t(noteMessage)}
            </p>
          ) : (
            <span />
          )}
          <p id="report-note-count" className="tabular shrink-0 text-muted-foreground">
            {noteLength} / {NOTE_LIMIT}
          </p>
        </div>
      </div>

      {formError ? (
        <p role="alert" className="rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
          {formError}
        </p>
      ) : null}

      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" onClick={onDone} disabled={report.isPending}>
          {t('common.cancel')}
        </Button>
        <Button type="submit" loading={report.isPending}>
          {t('result.report.send')}
        </Button>
      </DialogFooter>
    </form>
  );
}

export interface ReportIssueDialogProps {
  attemptId: string;
  /** The question being reported. The dialog is open while this is set. */
  question: ReviewQuestion | null;
  onClose: () => void;
}

export function ReportIssueDialog({ attemptId, question, onClose }: ReportIssueDialogProps) {
  const { t } = useTranslation();

  return (
    <Dialog open={question !== null} onOpenChange={(open) => (open ? undefined : onClose())}>
      <DialogContent>
        {question ? (
          <>
            <DialogHeader>
              <DialogTitle>{t('result.report.title', { number: question.number })}</DialogTitle>
              <DialogDescription>{t('result.report.hint')}</DialogDescription>
            </DialogHeader>
            {/* Keyed by question so every report starts with an empty form. */}
            <ReportForm key={question.id} attemptId={attemptId} question={question} onDone={onClose} />
          </>
        ) : null}
      </DialogContent>
    </Dialog>
  );
}
