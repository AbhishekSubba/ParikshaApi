import { useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { Controller, useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { Info, Save, Send } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage, isApiError } from '@/api/errors';
import { paths } from '@/app/paths';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { ErrorState } from '@/components/common/ErrorState';
import { PageHeader } from '@/components/common/PageHeader';
import { RichEditor } from '@/components/common/RichEditor';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { Skeleton } from '@/components/ui/skeleton';
import { examFamilies } from '@/config/exams';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { useUnsavedChangesGuard } from '@/hooks/useUnsavedChangesGuard';
import { formatNumber } from '@/lib/format';
import { checklistFor, isPublishable } from '@/lib/questionRules';
import { questionFormSchema, type QuestionForm } from '@/schemas/question.schema';
import type { ExamFamily, QuestionDetail, QuestionType, SaveQuestionRequest } from '@/types';
import { isTranslationKey } from '../lib/message';
import { subjectsOf, topicsOf } from '../lib/taxonomy';
import { QuestionStatusBadge } from '../components/StatusBadge';
import { useCreateQuestion, useQuestion, useTaxonomy, useUpdateQuestion } from '../queries';
import { EditorSidebar } from './components/EditorSidebar';
import { OptionsEditor } from './components/OptionsEditor';
import { TypeCards } from './components/TypeCards';
import { difficulties } from './lib/filters';
import { defaultMarks, emptyForm, formFromDetail, inputFromForm } from './lib/questionForm';

function EditorSkeleton() {
  return (
    <div aria-hidden="true" className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_340px]">
      <div className="space-y-4">
        <Skeleton className="h-24 rounded-2xl" />
        <Skeleton className="h-48 rounded-2xl" />
        <Skeleton className="h-72 rounded-2xl" />
      </div>
      <Skeleton className="h-96 rounded-2xl" />
    </div>
  );
}

function FieldError({ id, message }: { id: string; message: string | undefined }) {
  const { t } = useTranslation();
  if (!message) return null;
  return (
    <p id={id} role="alert" className="text-sm font-semibold text-destructive-text">
      {isTranslationKey(message) ? t(message) : message}
    </p>
  );
}

function timeText(date: Date): string {
  return new Intl.DateTimeFormat('en-IN', { hour: 'numeric', minute: '2-digit', hour12: true, timeZone: 'Asia/Kolkata' }).format(date).toLowerCase();
}

interface EditorProps {
  /** The question being edited, or undefined for a new one. */
  detail: QuestionDetail | undefined;
}

function QuestionEditor({ detail }: EditorProps) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const location = useLocation();
  const taxonomy = useTaxonomy();
  const create = useCreateQuestion();
  const update = useUpdateQuestion(detail?.id ?? '');

  const [pending, setPending] = useState<'draft' | 'published' | null>(null);
  const [status, setStatus] = useState<QuestionDetail['status'] | null>(detail?.status ?? null);
  // A new question moves to its own address after the first save, and carries the time of that save along.
  const [savedAt, setSavedAt] = useState<Date | null>(() => {
    const carried = (location.state as { savedAt?: number } | null)?.savedAt;
    return typeof carried === 'number' ? new Date(carried) : null;
  });
  const [showMissing, setShowMissing] = useState(false);
  const [formError, setFormError] = useState<string | null>(null);

  const {
    control,
    register,
    handleSubmit,
    watch,
    setValue,
    getValues,
    setError,
    reset,
    formState: { errors, isDirty },
  } = useForm<QuestionForm>({
    resolver: zodResolver(questionFormSchema),
    defaultValues: detail ? formFromDetail(detail) : emptyForm(),
  });

  const guard = useUnsavedChangesGuard(isDirty);

  const exam = watch('exam');
  const type = watch('type');
  const subject = watch('subject');
  const topic = watch('topic');
  const options = watch('options');
  const correctKeys = watch('correctKeys');
  const figureSrc = watch('figureSrc');
  const [id, setId] = useState(detail?.id ?? null);

  useDocumentTitle(id ? t('admin.editor.editTitle', { id }) : t('admin.editor.newTitle'));

  const subjects = subjectsOf(taxonomy.data ?? [], exam);
  const topics = topicsOf(taxonomy.data ?? [], exam, subject);

  /** Marks follow the exam pattern until the teacher types their own. */
  function marksFollowPattern(): boolean {
    const now = getValues();
    const standard = defaultMarks(now.exam, now.type);
    return now.marksCorrect === standard.marksCorrect && now.marksLost === standard.marksLost;
  }

  function changeExam(next: ExamFamily): void {
    const follow = marksFollowPattern();
    setValue('exam', next, { shouldDirty: true });
    // Subjects and topics belong to one exam.
    setValue('subject', '', { shouldDirty: true });
    setValue('topic', '', { shouldDirty: true });
    if (follow) {
      const standard = defaultMarks(next, getValues('type'));
      setValue('marksCorrect', standard.marksCorrect, { shouldDirty: true });
      setValue('marksLost', standard.marksLost, { shouldDirty: true });
    }
  }

  function changeType(next: QuestionType): void {
    const follow = marksFollowPattern();
    setValue('type', next, { shouldDirty: true });
    if (next !== 'multiple') {
      const first = getValues('correctKeys')[0];
      setValue('correctKeys', first ? [first] : [], { shouldDirty: true });
    }
    if (follow) {
      const standard = defaultMarks(getValues('exam'), next);
      setValue('marksCorrect', standard.marksCorrect, { shouldDirty: true });
      setValue('marksLost', standard.marksLost, { shouldDirty: true });
    }
    setShowMissing(false);
  }

  async function save(target: 'draft' | 'published', values: QuestionForm): Promise<void> {
    setFormError(null);
    const question = inputFromForm(values);

    if (target === 'published' && !isPublishable(question)) {
      setShowMissing(true);
      toast.error(t('admin.editor.notReady'));
      return;
    }

    const request: SaveQuestionRequest = { question, status: target };
    setPending(target);
    try {
      const saved = id ? await update.mutateAsync(request) : await create.mutateAsync(request);
      reset(values);
      setShowMissing(false);
      setStatus(saved.status);
      setSavedAt(new Date());
      setId(saved.id);

      if (target === 'published') {
        toast.success(t('admin.editor.published', { id: saved.id }));
        guard.allowNextNavigation();
        navigate(paths.admin.questions);
        return;
      }

      toast.success(t('admin.editor.draftSaved'));
      if (!detail) {
        // The next save is an edit of this question, so the address changes to its own.
        guard.allowNextNavigation();
        navigate(paths.admin.questionEdit(saved.id), { replace: true, state: { savedAt: Date.now() } });
      }
    } catch (error) {
      if (isApiError(error) && error.code === 'QUESTION_INCOMPLETE') setShowMissing(true);
      if (isApiError(error) && error.details?.subject?.[0]) setError('subject', { message: error.details.subject[0] });
      if (isApiError(error) && error.details?.topic?.[0]) setError('topic', { message: error.details.topic[0] });
      setFormError(errorMessage(error));
      toast.error(target === 'published' ? t('admin.editor.publishFailed') : t('admin.editor.saveFailed'));
    } finally {
      setPending(null);
    }
  }

  const missing = checklistFor(inputFromForm(getValues())).filter((item) => !item.done);
  const missingOptions = showMissing && missing.some((item) => item.id === 'options');
  const missingAnswer = showMissing && missing.some((item) => item.id === 'answer');
  const missingStem = showMissing && missing.some((item) => item.id === 'stem');
  const missingPassage = showMissing && missing.some((item) => item.id === 'passage');
  const missingSolution = showMissing && missing.some((item) => item.id === 'solution');
  const missingNumeric = showMissing && missing.some((item) => item.id === 'numeric');

  const busy = pending !== null;
  const statusLine = savedAt
    ? t(status === 'published' ? 'admin.editor.savedPublished' : 'admin.editor.savedDraft', { time: timeText(savedAt) })
    : id
      ? undefined
      : t('admin.editor.notSaved');

  return (
    <form noValidate onSubmit={(event) => event.preventDefault()} className="space-y-4">
      <nav aria-label={t('admin.editor.breadcrumb')} className="text-sm text-muted-foreground">
        <Link to={paths.admin.questions} className="font-semibold text-primary-text hover:underline">
          {t('nav.questionBank')}
        </Link>
        <span aria-hidden="true"> / </span>
        <span aria-current="page">{id ?? t('admin.editor.newTitle')}</span>
      </nav>

      <PageHeader
        title={id ? t('admin.editor.editTitle', { id }) : t('admin.editor.newTitle')}
        {...(statusLine ? { description: statusLine } : {})}
        actions={
          <>
            {status ? <QuestionStatusBadge status={status} /> : null}
            <Button variant="secondary" loading={pending === 'draft'} disabled={busy} onClick={() => void handleSubmit((values) => save('draft', values))()}>
              <Save aria-hidden="true" />
              {t('admin.editor.saveDraft')}
            </Button>
            <Button loading={pending === 'published'} disabled={busy} onClick={() => void handleSubmit((values) => save('published', values))()}>
              <Send aria-hidden="true" />
              {t('admin.editor.publish')}
            </Button>
          </>
        }
      />

      {detail && detail.usedInTests > 0 ? (
        <p className="flex items-start gap-2 rounded-xl bg-primary-soft p-3 text-sm text-primary-text">
          <Info className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
          {t('admin.editor.usedWarning', { count: detail.usedInTests, formatted: formatNumber(detail.usedInTests) })}
        </p>
      ) : null}

      {formError ? (
        <p role="alert" className="rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
          {formError}
        </p>
      ) : null}

      <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_340px]">
        <div className="min-w-0 space-y-4">
          <Card className="space-y-4 p-4 sm:p-5">
            <TypeCards value={type} onChange={changeType} disabled={busy} />

            <div className="grid gap-3 sm:grid-cols-2">
              <div className="space-y-1.5">
                <Label htmlFor="q-exam">{t('admin.questions.exam')}</Label>
                <Select id="q-exam" value={exam} onChange={(event) => changeExam(examFamilies.find((family) => family === event.target.value) ?? exam)}>
                  {examFamilies.map((family) => (
                    <option key={family} value={family}>
                      {t(`exam.family.${family}`)}
                    </option>
                  ))}
                </Select>
              </div>

              <div className="space-y-1.5">
                <Label htmlFor="q-difficulty">{t('admin.questions.difficulty')}</Label>
                <Select id="q-difficulty" {...register('difficulty')}>
                  {difficulties.map((level) => (
                    <option key={level} value={level}>
                      {t(`result.difficulty.${level}`)}
                    </option>
                  ))}
                </Select>
              </div>

              <div className="space-y-1.5">
                <Label htmlFor="q-subject">{t('admin.questions.subject')}</Label>
                <Select
                  id="q-subject"
                  invalid={Boolean(errors.subject)}
                  aria-describedby={errors.subject ? 'q-subject-error' : undefined}
                  value={subject}
                  onChange={(event) => {
                    setValue('subject', event.target.value, { shouldDirty: true, shouldValidate: Boolean(errors.subject) });
                    setValue('topic', '', { shouldDirty: true });
                  }}
                >
                  <option value="">{t('admin.questions.chooseSubject')}</option>
                  {subjects.map((name) => (
                    <option key={name} value={name}>
                      {name}
                    </option>
                  ))}
                </Select>
                <FieldError id="q-subject-error" message={errors.subject?.message} />
              </div>

              <div className="space-y-1.5">
                <Label htmlFor="q-topic">{t('admin.questions.topic')}</Label>
                <Select
                  id="q-topic"
                  invalid={Boolean(errors.topic)}
                  aria-describedby={errors.topic ? 'q-topic-error' : undefined}
                  disabled={!subject}
                  value={topic}
                  onChange={(event) => setValue('topic', event.target.value, { shouldDirty: true, shouldValidate: Boolean(errors.topic) })}
                >
                  <option value="">{subject ? t('admin.questions.chooseTopic') : t('admin.questions.chooseSubjectFirst')}</option>
                  {topics.map((name) => (
                    <option key={name} value={name}>
                      {name}
                    </option>
                  ))}
                </Select>
                <FieldError id="q-topic-error" message={errors.topic?.message} />
              </div>

              <div className="space-y-1.5">
                <Label htmlFor="q-marks">{t('admin.editor.marksCorrect')}</Label>
                <Input
                  id="q-marks"
                  type="number"
                  inputMode="decimal"
                  step="0.25"
                  min="0"
                  invalid={Boolean(errors.marksCorrect)}
                  aria-describedby={errors.marksCorrect ? 'q-marks-error' : 'q-marks-help'}
                  {...register('marksCorrect', { valueAsNumber: true })}
                />
                <FieldError id="q-marks-error" message={errors.marksCorrect?.message} />
              </div>

              <div className="space-y-1.5">
                <Label htmlFor="q-lost">{t('admin.editor.marksLost')}</Label>
                <Input
                  id="q-lost"
                  type="number"
                  inputMode="decimal"
                  step="0.25"
                  min="0"
                  invalid={Boolean(errors.marksLost)}
                  aria-describedby={errors.marksLost ? 'q-lost-error' : 'q-marks-help'}
                  {...register('marksLost', { valueAsNumber: true })}
                />
                <FieldError id="q-lost-error" message={errors.marksLost?.message} />
              </div>
            </div>
            <p id="q-marks-help" className="text-xs text-muted-foreground">
              {t('admin.editor.marksHelp')}
            </p>
          </Card>

          {type === 'passage' ? (
            <Card className="space-y-3 p-4 sm:p-5">
              <h2 className="text-base font-bold">{t('admin.editor.passageTitle')}</h2>
              <div className="space-y-1.5">
                <Label htmlFor="q-passage-title">{t('admin.editor.passageHeading')}</Label>
                <Input id="q-passage-title" placeholder={t('admin.editor.passageHeadingPlaceholder')} {...register('passageTitle')} />
              </div>
              <div className="space-y-1.5">
                <span id="q-passage-label" className="text-sm font-semibold">
                  {t('admin.editor.passageBody')}
                </span>
                <Controller
                  control={control}
                  name="passageBody"
                  render={({ field }) => (
                    <RichEditor
                      value={field.value}
                      onChange={field.onChange}
                      onBlur={field.onBlur}
                      labelledBy="q-passage-label"
                      invalid={missingPassage}
                      minHeightClass="min-h-40"
                      placeholder={t('admin.editor.passagePlaceholder')}
                    />
                  )}
                />
                {missingPassage ? (
                  <p role="alert" className="text-sm font-semibold text-destructive-text">
                    {t('admin.editor.check.passage')}
                  </p>
                ) : null}
              </div>
            </Card>
          ) : null}

          <Card className="space-y-3 p-4 sm:p-5">
            <div className="space-y-1.5">
              <span id="q-stem-label" className="text-sm font-semibold">
                {t('admin.editor.stemLabel')}
              </span>
              <Controller
                control={control}
                name="stem"
                render={({ field }) => (
                  <RichEditor
                    value={field.value}
                    onChange={field.onChange}
                    onBlur={field.onBlur}
                    labelledBy="q-stem-label"
                    invalid={missingStem}
                    minHeightClass="min-h-36"
                    placeholder={t('admin.editor.stemPlaceholder')}
                  />
                )}
              />
              {missingStem ? (
                <p role="alert" className="text-sm font-semibold text-destructive-text">
                  {t('admin.editor.check.stem')}
                </p>
              ) : null}
            </div>

            <details className="rounded-xl border bg-muted/40 p-3" open={Boolean(figureSrc)}>
              <summary className="min-h-8 cursor-pointer text-sm font-semibold">{t('admin.editor.figureSummary')}</summary>
              <div className="mt-3 grid gap-3 sm:grid-cols-2">
                <div className="space-y-1.5 sm:col-span-2">
                  <Label htmlFor="q-figure-src">{t('admin.editor.figureSrc')}</Label>
                  <Input id="q-figure-src" type="url" inputMode="url" placeholder="https://" {...register('figureSrc')} />
                </div>
                <div className="space-y-1.5">
                  <Label htmlFor="q-figure-alt">{t('admin.editor.figureAlt')}</Label>
                  <Input
                    id="q-figure-alt"
                    invalid={Boolean(errors.figureAlt)}
                    aria-describedby={errors.figureAlt ? 'q-figure-alt-error' : 'q-figure-alt-help'}
                    {...register('figureAlt')}
                  />
                  {errors.figureAlt ? <FieldError id="q-figure-alt-error" message={errors.figureAlt.message} /> : <p id="q-figure-alt-help" className="text-xs text-muted-foreground">{t('admin.editor.figureAltHelp')}</p>}
                </div>
                <div className="space-y-1.5">
                  <Label htmlFor="q-figure-caption">{t('admin.editor.figureCaption')}</Label>
                  <Input id="q-figure-caption" {...register('figureCaption')} />
                </div>
              </div>
            </details>
          </Card>

          {type === 'numerical' ? (
            <Card className="space-y-3 p-4 sm:p-5">
              <h2 className="text-base font-bold">{t('admin.editor.numericTitle')}</h2>
              <div className="grid gap-3 sm:grid-cols-2">
                <div className="space-y-1.5">
                  <Label htmlFor="q-numeric">{t('admin.editor.numericValue')}</Label>
                  <Input
                    id="q-numeric"
                    inputMode="decimal"
                    autoComplete="off"
                    invalid={Boolean(errors.numericValue) || missingNumeric}
                    aria-describedby={errors.numericValue ? 'q-numeric-error' : undefined}
                    {...register('numericValue')}
                  />
                  <FieldError id="q-numeric-error" message={errors.numericValue?.message} />
                  {missingNumeric && !errors.numericValue ? (
                    <p role="alert" className="text-sm font-semibold text-destructive-text">
                      {t('admin.editor.check.numeric')}
                    </p>
                  ) : null}
                </div>
                <div className="space-y-1.5">
                  <Label htmlFor="q-tolerance">{t('admin.editor.numericTolerance')}</Label>
                  <Input
                    id="q-tolerance"
                    inputMode="decimal"
                    autoComplete="off"
                    invalid={Boolean(errors.numericTolerance)}
                    aria-describedby={errors.numericTolerance ? 'q-tolerance-error' : 'q-tolerance-help'}
                    {...register('numericTolerance')}
                  />
                  {errors.numericTolerance ? <FieldError id="q-tolerance-error" message={errors.numericTolerance.message} /> : <p id="q-tolerance-help" className="text-xs text-muted-foreground">{t('admin.editor.numericHelp')}</p>}
                </div>
              </div>
            </Card>
          ) : (
            <Card className="p-4 sm:p-5">
              <OptionsEditor
                control={control}
                multiple={type === 'multiple'}
                options={options}
                correctKeys={correctKeys}
                onCorrectChange={(keys) => setValue('correctKeys', keys, { shouldDirty: true })}
                errors={errors}
                showMissing={{ options: missingOptions, answer: missingAnswer }}
              />
            </Card>
          )}

          <Card className="space-y-1.5 p-4 sm:p-5">
            <span id="q-solution-label" className="text-sm font-semibold">
              {t('admin.editor.solutionLabel')}
            </span>
            <Controller
              control={control}
              name="solution"
              render={({ field }) => (
                <RichEditor
                  value={field.value}
                  onChange={field.onChange}
                  onBlur={field.onBlur}
                  labelledBy="q-solution-label"
                  invalid={missingSolution}
                  minHeightClass="min-h-28"
                  placeholder={t('admin.editor.solutionPlaceholder')}
                />
              )}
            />
            {missingSolution ? (
              <p role="alert" className="text-sm font-semibold text-destructive-text">
                {t('admin.editor.check.solution')}
              </p>
            ) : null}
          </Card>
        </div>

        <aside aria-label={t('admin.editor.sidebarLabel')} className="min-w-0 lg:sticky lg:top-4 lg:self-start">
          <Card className="p-4 sm:p-5">
            <EditorSidebar control={control} highlightMissing={showMissing} />
          </Card>
        </aside>
      </div>

      <ConfirmDialog
        open={guard.isBlocked}
        onOpenChange={(open) => {
          if (!open) guard.stay();
        }}
        title={t('admin.editor.leaveTitle')}
        description={t('admin.editor.leaveText')}
        confirmLabel={t('admin.editor.leaveConfirm')}
        tone="destructive"
        onConfirm={() => guard.proceed()}
      />
    </form>
  );
}

export function QuestionEditorPage() {
  const { t } = useTranslation();
  const { questionId } = useParams();
  const query = useQuestion(questionId);

  // A new question has no id in the address. The key gives every question its own fresh form.
  if (!questionId) return <QuestionEditor key="new" detail={undefined} />;

  if (query.isPending) {
    return (
      <div role="status" aria-label={t('common.loading')}>
        <EditorSkeleton />
      </div>
    );
  }

  if (query.isError) {
    return (
      <div className="space-y-4">
        <ErrorState error={query.error} title={t('admin.editor.loadFailed')} onRetry={() => void query.refetch()} />
        <div className="text-center">
          <Button asChild variant="secondary">
            <Link to={paths.admin.questions}>{t('admin.editor.backToBank')}</Link>
          </Button>
        </div>
      </div>
    );
  }

  return <QuestionEditor key={query.data.id} detail={query.data} />;
}
