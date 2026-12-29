import { useMemo, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { BarChart3, Save, Send } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage, isApiError } from '@/api/errors';
import { paths } from '@/app/paths';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { ErrorState } from '@/components/common/ErrorState';
import { PageHeader } from '@/components/common/PageHeader';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { useUnsavedChangesGuard } from '@/hooks/useUnsavedChangesGuard';
import { formatDateTime } from '@/lib/format';
import { addedQuestions, neededQuestions, scheduleBlockers } from '@/lib/testRules';
import type { BuilderSection, ExamId, QuestionListItem, TestDetail, TestDraft, TestStatus } from '@/types';
import { TestStatusBadge } from '../components/StatusBadge';
import { useCreateTest, useScheduleTest, useSeriesOptions, useTest, useUpdateTest } from '../queries';
import { DetailsCard } from './components/DetailsCard';
import { QuestionPicker } from './components/QuestionPicker';
import { ReadinessBanner } from './components/ReadinessBanner';
import { RulesCard } from './components/RulesCard';
import { SectionsCard } from './components/SectionsCard';
import { SummaryCard } from './components/SummaryCard';
import { TimingCard } from './components/TimingCard';
import { draftFromDetail, fieldErrors, newDraft, patternFor } from './lib/draft';

type Attempt = 'none' | 'save' | 'schedule';

function BuilderSkeleton() {
  return (
    <div aria-hidden="true" className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_320px]">
      <div className="space-y-4">
        <Skeleton className="h-64 rounded-2xl" />
        <Skeleton className="h-36 rounded-2xl" />
        <Skeleton className="h-56 rounded-2xl" />
      </div>
      <div className="space-y-4">
        <Skeleton className="h-48 rounded-2xl" />
        <Skeleton className="h-64 rounded-2xl" />
      </div>
    </div>
  );
}

function TestBuilder({ detail }: { detail: TestDetail | undefined }) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const seriesOptions = useSeriesOptions();
  const create = useCreateTest();
  const update = useUpdateTest(detail?.id ?? '');
  const schedule = useScheduleTest(detail?.id ?? null);

  const [initial] = useState<TestDraft>(() => (detail ? draftFromDetail(detail) : newDraft()));
  const [draft, setDraft] = useState<TestDraft>(initial);
  const [baseline, setBaseline] = useState(() => JSON.stringify(initial));
  const [known, setKnown] = useState<ReadonlyMap<string, QuestionListItem>>(() => new Map((detail?.questions ?? []).map((question) => [question.id, question] as const)));
  const [status, setStatus] = useState<TestStatus>(detail?.status ?? 'draft');
  const [attempt, setAttempt] = useState<Attempt>('none');
  const [serverProblems, setServerProblems] = useState<string[]>([]);
  const [pickerOpen, setPickerOpen] = useState(false);
  const [pending, setPending] = useState<'save' | 'schedule' | null>(null);

  const id = detail?.id ?? null;
  const locked = status === 'live' || status === 'ended';
  const dirty = JSON.stringify(draft) !== baseline;
  const guard = useUnsavedChangesGuard(dirty);

  useDocumentTitle(id ? t('admin.tests.editTitle') : t('admin.tests.createTitle'));

  const now = new Date();
  const blockers = useMemo(() => scheduleBlockers(draft, new Date()), [draft]);
  const errors = attempt === 'none' ? {} : fieldErrors(draft, now);
  // After a first "Save draft" only the name and the duration are required. Scheduling wants everything.
  const shownErrors = attempt === 'schedule' ? errors : { ...(errors.name ? { name: errors.name } : {}), ...(errors.duration ? { duration: errors.duration } : {}) };
  const missingTimes = attempt === 'schedule' ? blockers.flatMap((blocker) => (blocker.code === 'section-time' ? [blocker.sectionName] : [])) : [];

  const taken = useMemo(() => new Set(draft.sections.flatMap((section) => section.questionIds)), [draft.sections]);
  const added = addedQuestions(draft.sections);
  const needed = neededQuestions(draft.sections);

  function change(patch: Partial<TestDraft>): void {
    setDraft((current) => ({ ...current, ...patch }));
    setServerProblems([]);
  }

  function changeExam(exam: ExamId): void {
    const stillFits = (seriesOptions.data ?? []).some((option) => option.id === draft.seriesId && option.exam === exam);
    change({ ...patternFor(exam), ...(stillFits ? {} : { seriesId: '' }) });
  }

  function remove(sectionId: string, questionId: string): void {
    change({
      sections: draft.sections.map((section) => (section.id === sectionId ? { ...section, questionIds: section.questionIds.filter((item) => item !== questionId) } : section)),
    });
  }

  function addQuestions(sectionId: string, questions: QuestionListItem[]): void {
    setKnown((current) => {
      const next = new Map(current);
      questions.forEach((question) => next.set(question.id, question));
      return next;
    });
    change({
      sections: draft.sections.map((section) =>
        section.id === sectionId
          ? { ...section, questionIds: [...section.questionIds, ...questions.map((question) => question.id).filter((item) => !section.questionIds.includes(item))].slice(0, section.questionCount) }
          : section,
      ),
    });
    toast.success(t('admin.tests.picker.addedToast', { count: questions.length }));
  }

  function setSectionTime(sectionId: string, minutes: number | undefined): void {
    change({
      sections: draft.sections.map((section) => {
        if (section.id !== sectionId) return section;
        const next: BuilderSection = { ...section };
        if (minutes === undefined || !Number.isFinite(minutes)) delete next.durationMinutes;
        else next.durationMinutes = minutes;
        return next;
      }),
    });
  }

  /** After a save the form is the new "saved" version, and a new test moves to the address of its own. */
  function afterSave(saved: TestDetail, message: string, leaveTo?: string): void {
    setBaseline(JSON.stringify(draft));
    setStatus(saved.status);
    setServerProblems([]);
    toast.success(message);
    if (leaveTo) {
      guard.allowNextNavigation();
      navigate(leaveTo);
    } else if (!detail) {
      guard.allowNextNavigation();
      navigate(paths.admin.testBuilder(saved.id), { replace: true });
    }
  }

  async function saveDraft(): Promise<void> {
    setAttempt((current) => (current === 'schedule' ? current : 'save'));
    const problems = fieldErrors(draft, new Date());
    if (problems.name || problems.duration) {
      toast.error(t('admin.tests.fixFields'));
      return;
    }
    setPending('save');
    try {
      const saved = id ? await update.mutateAsync({ test: draft }) : await create.mutateAsync({ test: draft });
      const wentBack = status === 'scheduled' && saved.status === 'draft';
      afterSave(saved, wentBack ? t('admin.tests.backToDraft') : id ? t('admin.tests.changesSaved') : t('admin.tests.draftSaved'));
    } catch (error) {
      toast.error(errorMessage(error));
    } finally {
      setPending(null);
    }
  }

  async function scheduleNow(): Promise<void> {
    setAttempt('schedule');
    if (scheduleBlockers(draft, new Date()).length > 0) {
      toast.error(t('admin.tests.notReady'));
      return;
    }
    setPending('schedule');
    try {
      const saved = await schedule.mutateAsync({ test: draft });
      afterSave(saved, t('admin.tests.scheduledToast', { when: saved.opensAt ? formatDateTime(saved.opensAt) : '' }), paths.admin.tests);
    } catch (error) {
      if (isApiError(error) && error.details?.test) setServerProblems(error.details.test);
      toast.error(errorMessage(error));
    } finally {
      setPending(null);
    }
  }

  const busy = pending !== null;
  const title = id ? t('admin.tests.editTitle') : t('admin.tests.createTitle');

  return (
    <div className="space-y-4">
      <nav aria-label={t('admin.editor.breadcrumb')} className="text-sm text-muted-foreground">
        <Link to={paths.admin.tests} className="font-semibold text-primary-text hover:underline">
          {t('nav.testsAdmin')}
        </Link>
        <span aria-hidden="true"> / </span>
        <span aria-current="page">{draft.name.trim() || title}</span>
      </nav>

      <PageHeader
        title={title}
        description={draft.name.trim() || t('admin.tests.untitled')}
        actions={
          <>
            <TestStatusBadge status={status} />
            {status === 'ended' && id ? (
              <Button asChild variant="secondary">
                <Link to={`${paths.admin.analytics}?test=${id}`}>
                  <BarChart3 aria-hidden="true" />
                  {t('admin.tests.viewResults')}
                </Link>
              </Button>
            ) : null}
            {locked ? null : status === 'scheduled' ? (
              <Button loading={pending === 'save'} disabled={busy} onClick={() => void saveDraft()}>
                <Save aria-hidden="true" />
                {t('admin.tests.saveChanges')}
              </Button>
            ) : (
              <>
                <Button variant="secondary" loading={pending === 'save'} disabled={busy} onClick={() => void saveDraft()}>
                  <Save aria-hidden="true" />
                  {t('admin.tests.saveDraft')}
                </Button>
                <Button loading={pending === 'schedule'} disabled={busy} onClick={() => void scheduleNow()}>
                  <Send aria-hidden="true" />
                  {t('admin.tests.schedule')}
                </Button>
              </>
            )}
          </>
        }
      />

      <ReadinessBanner status={status} blockers={blockers} opensAt={draft.opensAt} serverProblems={serverProblems} />

      <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_320px]">
        <div className="min-w-0 space-y-4">
          <DetailsCard draft={draft} seriesOptions={seriesOptions.data} errors={shownErrors} disabled={locked} onChange={change} onExamChange={changeExam} />
          <TimingCard
            timingMode={draft.timingMode}
            sections={draft.sections}
            disabled={locked}
            missingTimes={missingTimes}
            onModeChange={(timingMode) => change({ timingMode })}
            onSectionTime={setSectionTime}
          />
          <SectionsCard exam={draft.exam} sections={draft.sections} known={known} disabled={locked} onOpenPicker={() => setPickerOpen(true)} onRemove={remove} />
        </div>

        <aside aria-label={t('admin.tests.sidebarLabel')} className="min-w-0 space-y-4 lg:sticky lg:top-4 lg:self-start">
          <SummaryCard exam={draft.exam} added={added} needed={needed} durationMinutes={draft.durationMinutes} timingMode={draft.timingMode} status={status} />
          <RulesCard rules={draft.rules} disabled={locked} onChange={(rules) => change({ rules })} />
        </aside>
      </div>

      <QuestionPicker open={pickerOpen} onOpenChange={setPickerOpen} exam={draft.exam} sections={draft.sections} taken={taken} onAdd={addQuestions} />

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
    </div>
  );
}

export function TestBuilderPage() {
  const { t } = useTranslation();
  const { testId } = useParams();
  const query = useTest(testId);

  // A new test has no id in the address. The key gives every test its own fresh form.
  if (!testId) return <TestBuilder key="new" detail={undefined} />;

  if (query.isPending) {
    return (
      <div role="status" aria-label={t('common.loading')}>
        <BuilderSkeleton />
      </div>
    );
  }

  if (query.isError) {
    return (
      <div className="space-y-4">
        <ErrorState error={query.error} title={t('admin.tests.loadFailed')} onRetry={() => void query.refetch()} />
        <div className="text-center">
          <Button asChild variant="secondary">
            <Link to={paths.admin.tests}>{t('admin.tests.backToTests')}</Link>
          </Button>
        </div>
      </div>
    );
  }

  return <TestBuilder key={query.data.id} detail={query.data} />;
}
