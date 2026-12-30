import { useMemo, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { BarChart3, Check, MessageSquareWarning, Radio, Save, Send, Square } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage, isApiError } from '@/api/errors';
import { paths } from '@/app/paths';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { EmptyState } from '@/components/common/EmptyState';
import { ErrorState } from '@/components/common/ErrorState';
import { NoteDialog } from '@/components/common/NoteDialog';
import { PageHeader } from '@/components/common/PageHeader';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { useAuth } from '@/hooks/useAuth';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { useUnsavedChangesGuard } from '@/hooks/useUnsavedChangesGuard';
import { formatDateTime } from '@/lib/format';
import { isAdmin } from '@/lib/permissions';
import { addedQuestions, neededQuestions, testBlockers } from '@/lib/testRules';
import type { BuilderSection, ExamId, MyTestSubjects, QuestionListItem, ReviewStatus, TestDetail, TestDraft, TestStatus } from '@/types';
import { TestStatusBadge } from '../components/StatusBadge';
import { useCreateTest, useMyTestSubjects, useSeriesOptions, useTest, useTestSteps, useUpdateTest } from '../queries';
import { DetailsCard } from './components/DetailsCard';
import { PublishDialog } from './components/PublishDialog';
import { QuestionPicker } from './components/QuestionPicker';
import { ReadinessBanner } from './components/ReadinessBanner';
import { RulesCard } from './components/RulesCard';
import { SectionsCard } from './components/SectionsCard';
import { SummaryCard } from './components/SummaryCard';
import { TimingCard } from './components/TimingCard';
import { ownExams, ownSections } from './lib/access';
import { draftFromDetail, fieldErrors, newDraft, patternFor } from './lib/draft';

type Attempt = 'none' | 'save' | 'finish';
type Pending = 'save' | 'submit' | 'approve' | null;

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

function TestBuilder({ detail, mine }: { detail: TestDetail | undefined; mine: MyTestSubjects }) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const seriesOptions = useSeriesOptions();
  const create = useCreateTest();
  const update = useUpdateTest(detail?.id ?? '');
  const steps = useTestSteps(detail?.id ?? '');
  const { user } = useAuth();
  const admin = isAdmin(user?.role);
  const exams = useMemo(() => ownExams(mine), [mine]);

  const [initial] = useState<TestDraft>(() => {
    if (detail) return draftFromDetail(detail);
    const fresh = newDraft(exams[0]);
    return { ...fresh, sections: ownSections(mine, fresh.exam, fresh.sections) };
  });
  const [draft, setDraft] = useState<TestDraft>(initial);
  const [baseline, setBaseline] = useState(() => JSON.stringify(initial));
  const [known, setKnown] = useState<ReadonlyMap<string, QuestionListItem>>(() => new Map((detail?.questions ?? []).map((question) => [question.id, question] as const)));
  // The test as the server knows it. Every save and every step answers with it.
  const status: TestStatus = detail?.status ?? 'draft';
  const review: ReviewStatus = detail?.reviewStatus ?? 'draft';
  const canEdit = detail?.canEdit ?? true;
  const [attempt, setAttempt] = useState<Attempt>('none');
  const [serverProblems, setServerProblems] = useState<string[]>([]);
  const [pickerOpen, setPickerOpen] = useState(false);
  const [pending, setPending] = useState<Pending>(null);
  // The version on this screen. The page may load a newer one in the background, and that one has not been read.
  const [readVersion, setReadVersion] = useState(detail?.submittedAt ?? null);
  const [publishOpen, setPublishOpen] = useState(false);
  const [changesOpen, setChangesOpen] = useState(false);
  const [closeOpen, setCloseOpen] = useState(false);

  const id = detail?.id ?? null;
  const locked = status === 'live' || status === 'ended' || !canEdit;
  const dirty = JSON.stringify(draft) !== baseline;
  const guard = useUnsavedChangesGuard(dirty);

  useDocumentTitle(id ? t('admin.tests.editTitle') : t('admin.tests.createTitle'));

  const blockers = useMemo(() => testBlockers(draft), [draft]);
  const errors = attempt === 'none' ? {} : fieldErrors(draft);
  // After a first "Save draft" only the name and the duration are required. Sending it for checking wants everything.
  const shownErrors = attempt === 'finish' ? errors : { ...(errors.name ? { name: errors.name } : {}), ...(errors.duration ? { duration: errors.duration } : {}) };
  const missingTimes = attempt === 'finish' ? blockers.flatMap((blocker) => (blocker.code === 'section-time' ? [blocker.sectionName] : [])) : [];

  const taken = useMemo(() => new Set(draft.sections.flatMap((section) => section.questionIds)), [draft.sections]);
  const added = addedQuestions(draft.sections);
  const needed = neededQuestions(draft.sections);

  function change(patch: Partial<TestDraft>): void {
    setDraft((current) => ({ ...current, ...patch }));
    setServerProblems([]);
  }

  function changeExam(exam: ExamId): void {
    const stillFits = (seriesOptions.data ?? []).some((option) => option.id === draft.seriesId && option.exam === exam);
    const pattern = patternFor(exam);
    change({ ...pattern, sections: ownSections(mine, exam, pattern.sections), ...(stillFits ? {} : { seriesId: '' }) });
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

  function setCount(sectionId: string, questionCount: number): void {
    change({ sections: draft.sections.map((section) => (section.id === sectionId ? { ...section, questionCount } : section)) });
  }

  // Sections of the exam pattern that were taken out, or that belong to another teacher's subject and are not offered.
  const missingSections = ownSections(mine, draft.exam, patternFor(draft.exam).sections).filter((section) => !draft.sections.some((item) => item.name === section.name));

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

  /** Saves the form. The saved version is the new "unchanged". */
  async function save(): Promise<TestDetail> {
    const saved = id ? await update.mutateAsync({ test: draft }) : await create.mutateAsync({ test: draft });
    setBaseline(JSON.stringify(draft));
    setReadVersion(saved.submittedAt ?? null);
    setServerProblems([]);
    return saved;
  }

  /** A new test moves to the address of its own after its first save. */
  function moveToOwnAddress(saved: TestDetail): void {
    if (detail) return;
    guard.allowNextNavigation();
    navigate(paths.admin.testBuilder(saved.id), { replace: true });
  }

  function showProblem(error: unknown): void {
    if (isApiError(error) && error.details?.test) setServerProblems(error.details.test);
    toast.error(errorMessage(error));
  }

  async function saveDraft(): Promise<void> {
    setAttempt((current) => (current === 'finish' ? current : 'save'));
    const problems = fieldErrors(draft);
    if (problems.name || problems.duration) {
      toast.error(t('admin.tests.fixFields'));
      return;
    }
    setPending('save');
    try {
      const saved = await save();
      const lostApproval = review !== 'draft' && review !== 'changes-requested' && saved.reviewStatus === 'draft';
      toast.success(t(lostApproval ? 'admin.tests.backToDraft' : id ? 'admin.tests.changesSaved' : 'admin.tests.draftSaved'));
      moveToOwnAddress(saved);
    } catch (error) {
      showProblem(error);
    } finally {
      setPending(null);
    }
  }

  /** Sends the test for checking, or approves it. What is on the screen is saved first, so that is what gets checked. */
  async function finish(step: 'submit' | 'approve'): Promise<void> {
    setAttempt('finish');
    if (blockers.length > 0) {
      toast.error(t('admin.tests.notReady'));
      return;
    }
    setPending(step);
    let saved: TestDetail | undefined;
    try {
      if (!id || dirty) saved = await save();
      const testId = saved?.id ?? id ?? '';
      if (step === 'approve') await steps.approve.mutateAsync(saved ? (saved.submittedAt ?? null) : readVersion);
      else setReadVersion((await steps.submit.mutateAsync(testId)).submittedAt ?? null);
      toast.success(t(step === 'approve' ? 'admin.tests.approvedToast' : 'admin.tests.submittedToast'));
    } catch (error) {
      showProblem(error);
    } finally {
      setPending(null);
      if (saved) moveToOwnAddress(saved);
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
            <TestStatusBadge status={status} review={review} />
            {status === 'ended' && id ? (
              <Button asChild variant="secondary">
                <Link to={`${paths.admin.analytics}?test=${id}`}>
                  <BarChart3 aria-hidden="true" />
                  {t('admin.tests.viewResults')}
                </Link>
              </Button>
            ) : null}
            {status === 'live' && canEdit ? (
              <Button variant="secondary" onClick={() => setCloseOpen(true)}>
                <Square aria-hidden="true" />
                {t('admin.tests.endTest')}
              </Button>
            ) : null}
            {locked ? null : (
              <Button variant="secondary" loading={pending === 'save'} disabled={busy} onClick={() => void saveDraft()}>
                <Save aria-hidden="true" />
                {t(id ? 'admin.tests.saveChanges' : 'admin.tests.saveDraft')}
              </Button>
            )}
            {!locked && (review === 'draft' || review === 'changes-requested') ? (
              <Button loading={pending === 'submit'} disabled={busy} onClick={() => void finish('submit')}>
                <Send aria-hidden="true" />
                {t('admin.tests.sendForCheck')}
              </Button>
            ) : null}
            {!locked && admin && (review === 'submitted' || review === 'approved') ? (
              <Button variant="secondary" disabled={busy || dirty} onClick={() => setChangesOpen(true)}>
                <MessageSquareWarning aria-hidden="true" />
                {t('admin.tests.requestChanges')}
              </Button>
            ) : null}
            {!locked && admin && review === 'submitted' ? (
              <Button loading={pending === 'approve'} disabled={busy} onClick={() => void finish('approve')}>
                <Check aria-hidden="true" />
                {t('admin.tests.approve')}
              </Button>
            ) : null}
            {!locked && review === 'approved' ? (
              <Button disabled={busy || dirty || blockers.length > 0} onClick={() => setPublishOpen(true)}>
                <Radio aria-hidden="true" />
                {t(status === 'scheduled' ? 'admin.tests.changeTime' : 'admin.tests.makeLive')}
              </Button>
            ) : null}
          </>
        }
      />

      <ReadinessBanner
        status={status}
        review={review}
        reviewNote={detail?.reviewNote}
        reviewedBy={detail?.reviewedBy ?? ''}
        blockers={blockers}
        opensAt={detail?.opensAt ?? null}
        closesAt={detail?.closesAt}
        canEdit={canEdit}
        serverProblems={serverProblems}
      />

      <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_320px]">
        <div className="min-w-0 space-y-4">
          <DetailsCard draft={draft} exams={exams} seriesOptions={seriesOptions.data} errors={shownErrors} disabled={locked} onChange={change} onExamChange={changeExam} />
          <TimingCard
            timingMode={draft.timingMode}
            sections={draft.sections}
            disabled={locked}
            missingTimes={missingTimes}
            onModeChange={(timingMode) => change({ timingMode })}
            onSectionTime={setSectionTime}
          />
          <SectionsCard exam={draft.exam} sections={draft.sections} known={known} disabled={locked} onOpenPicker={() => setPickerOpen(true)} onRemove={remove}
            onCountChange={setCount}
            onRemoveSection={(sectionId) => change({ sections: draft.sections.filter((section) => section.id !== sectionId) })}
            missing={missingSections}
            onAddSection={(section) => change({ sections: [...draft.sections, section] })}
          />
        </div>

        <aside aria-label={t('admin.tests.sidebarLabel')} className="min-w-0 space-y-4 lg:sticky lg:top-4 lg:self-start">
          <SummaryCard exam={draft.exam} added={added} needed={needed} durationMinutes={draft.durationMinutes} timingMode={draft.timingMode} status={status} review={review} />
          <RulesCard rules={draft.rules} disabled={locked} onChange={(rules) => change({ rules })} />
        </aside>
      </div>

      <QuestionPicker open={pickerOpen} onOpenChange={setPickerOpen} exam={draft.exam} sections={draft.sections} taken={taken} onAdd={addQuestions} />

      <PublishDialog
        open={publishOpen}
        onOpenChange={setPublishOpen}
        durationMinutes={draft.durationMinutes}
        onPublish={async (request) => {
          const saved = await steps.publish.mutateAsync(request);
          toast.success(saved.status === 'scheduled' && saved.opensAt ? t('admin.tests.scheduledToast', { when: formatDateTime(saved.opensAt) }) : t('admin.tests.liveToast'));
        }}
      />
      <NoteDialog
        open={changesOpen}
        onOpenChange={setChangesOpen}
        title={t('admin.tests.requestChanges')}
        description={t('admin.tests.changesText')}
        label={t('admin.tests.changesLabel')}
        emptyMessage={t('admin.tests.changesEmpty')}
        confirmLabel={t('admin.tests.sendBack')}
        onConfirm={async (note) => {
          await steps.requestChanges.mutateAsync(note);
          toast.success(t('admin.tests.sentBackToast'));
        }}
      />
      <ConfirmDialog
        open={closeOpen}
        onOpenChange={setCloseOpen}
        tone="destructive"
        title={t('admin.tests.endTitle')}
        description={t('admin.tests.endText')}
        confirmLabel={t('admin.tests.endTest')}
        onConfirm={async () => {
          try {
            await steps.close.mutateAsync();
            toast.success(t('admin.tests.endedToast'));
          } catch (error) {
            toast.error(errorMessage(error));
            throw error;
          }
        }}
      />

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
  const mine = useMyTestSubjects();

  if (mine.isError) return <ErrorState error={mine.error} title={t('admin.tests.loadFailed')} onRetry={() => void mine.refetch()} />;

  if (mine.data && !testId && !mine.data.all && mine.data.subjects.length === 0) {
    return <EmptyState title={t('admin.tests.noSubjectsTitle')} description={t('admin.tests.noSubjectsText')} />;
  }

  // A new test has no id in the address. The key gives every test its own fresh form.
  if (mine.data && !testId) return <TestBuilder key="new" detail={undefined} mine={mine.data} />;

  if (mine.isPending || (testId && query.isPending)) {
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

  if (!query.data) return null;
  return <TestBuilder key={query.data.id} detail={query.data} mine={mine.data} />;
}
