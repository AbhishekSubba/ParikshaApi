import { useState } from 'react';
import { Link } from 'react-router-dom';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { paths } from '@/app/paths';
import { EmptyState } from '@/components/common/EmptyState';
import { ErrorState } from '@/components/common/ErrorState';
import { FilterChips } from '@/components/common/FilterChips';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Skeleton } from '@/components/ui/skeleton';
import { useDebouncedValue } from '@/hooks/useDebouncedValue';
import { formatDateTime } from '@/lib/format';
import { addToTestSchema, type AddToTestForm } from '@/schemas/question.schema';
import type { AddQuestionsToTestResult, Id } from '@/types';
import { useAddQuestionsToTest, useTestPage } from '../../queries';

type Pickable = 'draft' | 'scheduled';

interface AddToTestFormProps {
  questionIds: Id[];
  onClose: () => void;
  onAdded: (testId: Id, result: AddQuestionsToTestResult) => void;
}

function AddToTestFormBody({ questionIds, onClose, onAdded }: AddToTestFormProps) {
  const { t } = useTranslation();
  const [status, setStatus] = useState<Pickable>('draft');
  const [search, setSearch] = useState('');
  const debounced = useDebouncedValue(search, 300);
  const tests = useTestPage({ status, page: 1, pageSize: 8, ...(debounced.trim() ? { search: debounced.trim() } : {}) });
  const add = useAddQuestionsToTest();
  const [formError, setFormError] = useState<string | null>(null);

  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<AddToTestForm>({ resolver: zodResolver(addToTestSchema), defaultValues: { testId: '' } });

  function submit(values: AddToTestForm): void {
    setFormError(null);
    add.mutate(
      { testId: values.testId, questionIds },
      {
        onSuccess: (result) => onAdded(values.testId, result),
        onError: (error) => {
          setFormError(errorMessage(error));
          toast.error(t('admin.questions.addToTest.failed'));
        },
      },
    );
  }

  const choiceError = errors.testId?.message;

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <FilterChips<Pickable>
        label={t('admin.questions.addToTest.statusLabel')}
        value={status}
        onChange={setStatus}
        options={[
          { value: 'draft', label: t('admin.tests.status.draft') },
          { value: 'scheduled', label: t('admin.tests.status.scheduled') },
        ]}
      />

      <div className="space-y-1.5">
        <Label htmlFor="add-test-search">{t('admin.questions.addToTest.search')}</Label>
        <Input id="add-test-search" type="search" value={search} onChange={(event) => setSearch(event.target.value)} />
      </div>

      <fieldset className="space-y-2" aria-describedby={choiceError ? 'add-test-error' : undefined}>
        <legend className="mb-1 text-sm font-semibold">{t('admin.questions.addToTest.chooseLegend')}</legend>

        {tests.isPending ? (
          <div role="status" aria-label={t('common.loading')} className="space-y-2">
            <Skeleton className="h-14 rounded-xl" />
            <Skeleton className="h-14 rounded-xl" />
            <Skeleton className="h-14 rounded-xl" />
          </div>
        ) : tests.isError ? (
          <ErrorState error={tests.error} onRetry={() => void tests.refetch()} />
        ) : tests.data.items.length === 0 ? (
          <EmptyState title={t('admin.questions.addToTest.noneTitle')} description={t('admin.questions.addToTest.noneText')} />
        ) : (
          <ul className="space-y-2">
            {tests.data.items.map((test) => (
              <li key={test.id}>
                <label className="flex min-h-14 cursor-pointer items-start gap-3 rounded-xl border border-input bg-card p-3 has-[:checked]:border-2 has-[:checked]:border-primary has-[:checked]:bg-primary-soft">
                  <input type="radio" value={test.id} className="mt-1 size-4 accent-[rgb(var(--primary))]" {...register('testId')} />
                  <span className="min-w-0 flex-1">
                    <span className="block text-sm font-semibold">{test.name}</span>
                    <span className="block text-xs text-muted-foreground">
                      {test.seriesName} · {t('admin.tests.addedOf', { added: test.addedQuestions, total: test.totalQuestions })}
                      {test.opensAt ? ` · ${formatDateTime(test.opensAt)}` : ` · ${t('admin.tests.noDate')}`}
                    </span>
                  </span>
                </label>
              </li>
            ))}
          </ul>
        )}

        {tests.data && tests.data.total > tests.data.items.length ? (
          <p className="text-xs text-muted-foreground">{t('admin.questions.addToTest.moreHint', { shown: tests.data.items.length, total: tests.data.total })}</p>
        ) : null}

        {choiceError ? (
          <p id="add-test-error" role="alert" className="text-sm font-semibold text-destructive-text">
            {t(choiceError)}
          </p>
        ) : null}
      </fieldset>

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
          {t('admin.questions.addToTest.submit', { count: questionIds.length })}
        </Button>
      </DialogFooter>
    </form>
  );
}

function ResultSummary({ testId, result, onClose }: { testId: Id; result: AddQuestionsToTestResult; onClose: () => void }) {
  const { t } = useTranslation();
  const skipped: { key: string; count: number }[] = [
    { key: 'alreadyInTest', count: result.alreadyInTest },
    { key: 'noMatchingSection', count: result.noMatchingSection },
    { key: 'sectionFull', count: result.sectionFull },
    { key: 'notPublished', count: result.notPublished },
  ].filter((line) => line.count > 0);

  return (
    <div className="space-y-4">
      <p role="status" className="text-sm font-semibold">
        {t('admin.questions.addToTest.added', { count: result.added })}
      </p>
      {skipped.length > 0 ? (
        <div className="space-y-1.5">
          <p className="text-sm font-semibold">{t('admin.questions.addToTest.skippedTitle')}</p>
          <ul className="list-disc space-y-1 pl-5 text-sm text-muted-foreground">
            {skipped.map((line) => (
              <li key={line.key}>{t(`admin.questions.addToTest.skipped.${line.key}`, { count: line.count })}</li>
            ))}
          </ul>
        </div>
      ) : null}
      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" onClick={onClose}>
          {t('admin.questions.addToTest.done')}
        </Button>
        <Button asChild>
          <Link to={paths.admin.testBuilder(testId)}>{t('admin.questions.addToTest.openBuilder')}</Link>
        </Button>
      </DialogFooter>
    </div>
  );
}

export interface AddToTestDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  questionIds: Id[];
  /** Called after questions were added, so the bank can clear its selection. */
  onAdded: () => void;
}

export function AddToTestDialog({ open, onOpenChange, questionIds, onAdded }: AddToTestDialogProps) {
  const { t } = useTranslation();
  const [outcome, setOutcome] = useState<{ testId: Id; result: AddQuestionsToTestResult } | null>(null);

  function close(): void {
    onOpenChange(false);
    setOutcome(null);
  }

  return (
    <Dialog open={open} onOpenChange={(next) => (next ? onOpenChange(true) : close())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{t('admin.questions.addToTest.title', { count: questionIds.length })}</DialogTitle>
          <DialogDescription>{outcome ? t('admin.questions.addToTest.resultHint') : t('admin.questions.addToTest.hint')}</DialogDescription>
        </DialogHeader>
        {outcome ? (
          <ResultSummary testId={outcome.testId} result={outcome.result} onClose={close} />
        ) : (
          <AddToTestFormBody
            questionIds={questionIds}
            onClose={close}
            onAdded={(testId, result) => {
              setOutcome({ testId, result });
              if (result.added > 0) {
                toast.success(t('admin.questions.addToTest.added', { count: result.added }));
                onAdded();
              }
            }}
          />
        )}
      </DialogContent>
    </Dialog>
  );
}
