import { useCallback, useEffect, useMemo, useReducer, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { paths } from '@/app/paths';
import { Sheet, SheetContent, SheetDescription, SheetTitle } from '@/components/ui/sheet';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { useMediaQuery } from '@/hooks/useMediaQuery';
import { useOnlineStatus } from '@/hooks/useOnlineStatus';
import type { AttemptSession } from '@/types';
import { AttemptActions } from './components/AttemptActions';
import { AttemptHeader } from './components/AttemptHeader';
import { InstructionsDialog } from './components/InstructionsDialog';
import { OfflineBanner } from './components/OfflineBanner';
import { PalettePanel, type PaletteSection } from './components/PalettePanel';
import { markingText } from './components/QuestionMeta';
import { QuestionView } from './components/QuestionView';
import { SaveStatusLine } from './components/SaveStatusLine';
import { SectionTabs, type SectionTab } from './components/SectionTabs';
import { SubmitDialog } from './components/SubmitDialog';
import { TabSwitchWarning } from './components/TabSwitchWarning';
import { TimeUpOverlay } from './components/TimeUpOverlay';
import { useAutosave, type Pending } from './hooks/useAutosave';
import { clearDraft, readDraft, useDraftBackup } from './hooks/useDraftBackup';
import { useFullscreen } from './hooks/useFullscreen';
import { useSubmitFlow } from './hooks/useSubmitFlow';
import { useTabSwitchGuard } from './hooks/useTabSwitchGuard';
import { instructionsFromSession } from './lib/instructionsData';
import { useRefreshTestLists } from './queries';
import {
  allAnswers,
  answeredCount,
  attemptReducer,
  countStatuses,
  createAttemptState,
  dirtyAnswers,
  mergeDraft,
  withTimeSpent,
  type AttemptState,
} from './state/attemptReducer';

export interface AttemptRunnerProps {
  session: AttemptSession;
  /** When the paper arrived on this device, in milliseconds. With the server's own time it gives the clock difference. */
  receivedAtMs: number;
}

function initialState(session: AttemptSession): { state: AttemptState; tabSwitchCount: number } {
  const base = createAttemptState(session.questions, session.answers, Date.now());
  const draft = readDraft(session.attemptId);
  return {
    state: draft ? mergeDraft(base, draft.answers) : base,
    tabSwitchCount: Math.max(session.tabSwitchCount, draft?.tabSwitchCount ?? 0),
  };
}

/**
 * The running test. It owns the answers (see attemptReducer), keeps the server and this device in step with them,
 * and ends the test when the student says so, when the clock runs out, or when too many warnings have been given.
 */
export function AttemptRunner({ session, receivedAtMs }: AttemptRunnerProps) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const refreshTestLists = useRefreshTestLists();
  const isDesktop = useMediaQuery('(min-width: 1024px)');
  const online = useOnlineStatus();
  const fullscreen = useFullscreen();
  useDocumentTitle(session.testName);

  const [start] = useState(() => initialState(session));
  const [state, dispatch] = useReducer(attemptReducer, start.state);
  const [tabSwitchCount, setTabSwitchCount] = useState(start.tabSwitchCount);
  const [finished, setFinished] = useState(false);
  const [paletteOpen, setPaletteOpen] = useState(false);
  const [instructionsOpen, setInstructionsOpen] = useState(false);
  const [submitOpen, setSubmitOpen] = useState(false);
  const [warningOpen, setWarningOpen] = useState(false);

  // The newest values, for code that runs later (saving, submitting) and must not use old ones.
  const stateRef = useRef(state);
  const tabRef = useRef(tabSwitchCount);
  stateRef.current = state;
  tabRef.current = tabSwitchCount;

  const serverOffsetMs = useMemo(() => Date.parse(session.serverNow) - receivedAtMs, [session.serverNow, receivedAtMs]);

  // ------------------------------------------------------------------ Saving
  const changeToken = state.version + tabSwitchCount;
  const read = useCallback((): Pending => {
    const { answers, versions } = dirtyAnswers(stateRef.current);
    return { answers, versions, tabSwitchCount: tabRef.current };
  }, []);
  const onSaved = useCallback((versions: Record<string, number>): void => dispatch({ type: 'synced', versions }), []);

  const autosave = useAutosave({
    attemptId: session.attemptId,
    read,
    changeToken,
    onSaved,
    savedTabSwitchCount: session.tabSwitchCount,
    enabled: !finished,
  });
  const everyAnswer = useMemo(() => allAnswers(state), [state.answers, state.order]);
  useDraftBackup(session.attemptId, everyAnswer, tabSwitchCount, changeToken);

  // ------------------------------------------------------------------ Ending the test
  const build = useCallback(
    () => ({ answers: allAnswers(withTimeSpent(stateRef.current, Date.now())), tabSwitchCount: tabRef.current }),
    [],
  );
  const onDone = useCallback((): void => {
    setFinished(true);
    clearDraft(session.attemptId);
    refreshTestLists(session.testId);
    navigate(paths.student.result(session.attemptId), { replace: true });
  }, [navigate, refreshTestLists, session.attemptId, session.testId]);

  const flow = useSubmitFlow({ attemptId: session.attemptId, flush: autosave.flush, build, onDone });
  const { submit } = flow;

  const handleExpire = useCallback((): void => {
    setSubmitOpen(false);
    setWarningOpen(false);
    void submit('timeout');
  }, [submit]);

  useTabSwitchGuard({
    enabled: session.warnOnTabSwitch && flow.forced === null && !finished,
    onReturn: () => {
      const next = tabRef.current + 1;
      tabRef.current = next;
      setTabSwitchCount(next);
      if (session.tabSwitchLimit > 0 && next >= session.tabSwitchLimit) {
        setSubmitOpen(false);
        setWarningOpen(false);
        void submit('tab-limit');
      } else {
        setWarningOpen(true);
      }
    },
  });

  // Closing the tab with answers that are not saved yet asks the student to confirm.
  useEffect(() => {
    if (finished) return undefined;
    const warn = (event: BeforeUnloadEvent): void => {
      if (Object.keys(stateRef.current.dirty).length === 0) return;
      event.preventDefault();
      event.returnValue = '';
    };
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [finished]);

  // ------------------------------------------------------------------ What is on screen
  const questionsById = useMemo(() => new Map(session.questions.map((question) => [question.id, question])), [session.questions]);
  const passagesById = useMemo(() => new Map(session.passages.map((passage) => [passage.id, passage])), [session.passages]);
  const instructions = useMemo(() => instructionsFromSession(session), [session]);

  const currentId = state.order[state.currentIndex] ?? '';
  const question = questionsById.get(currentId);
  const answer = state.answers[currentId];

  const sections = session.sections;
  const paletteSections = useMemo<PaletteSection[]>(
    () =>
      sections.map((section) => {
        const counts = countStatuses(state, section.questionIds);
        return {
          id: section.id,
          name: section.name,
          total: section.questionIds.length,
          answered: answeredCount(counts),
          counts,
          items: section.questionIds.map((id) => ({ id, number: questionsById.get(id)?.number ?? 0, status: state.answers[id]?.status ?? 'not-visited' })),
        };
      }),
    [sections, state, questionsById],
  );
  const sectionTabs: SectionTab[] = paletteSections.map((section) => ({ id: section.id, name: section.name, answered: section.answered, total: section.total }));
  const totalCounts = useMemo(() => countStatuses(state), [state]);

  if (!question || !answer) return null;

  const passage = question.passageId ? passagesById.get(question.passageId) : undefined;
  const passageSiblings = question.passageId
    ? session.questions.filter((other) => other.passageId === question.passageId).map((other) => ({ id: other.id, number: other.number }))
    : [];
  const isLast = state.currentIndex === state.order.length - 1;

  // ------------------------------------------------------------------ Actions
  const goToIndex = (index: number): void => dispatch({ type: 'goto', index, nowMs: Date.now() });
  const goToQuestion = (id: string): void => {
    const index = state.order.indexOf(id);
    if (index >= 0) goToIndex(index);
    setPaletteOpen(false);
  };
  const openSubmit = (): void => {
    flow.reset();
    setPaletteOpen(false);
    setSubmitOpen(true);
  };
  const saveAndNext = (): void => {
    // Saving a question marks it as reviewed, so the "review later" mark is lifted.
    dispatch({ type: 'setMarked', questionId: question.id, marked: false });
    if (isLast) openSubmit();
    else goToIndex(state.currentIndex + 1);
  };
  const markAndNext = (): void => {
    dispatch({ type: 'setMarked', questionId: question.id, marked: true });
    if (!isLast) goToIndex(state.currentIndex + 1);
  };
  const goToSection = (sectionId: string): void => {
    const first = sections.find((section) => section.id === sectionId)?.questionIds[0];
    if (first) goToQuestion(first);
  };

  const palette = (
    <PalettePanel
      key={question.sectionId}
      sections={paletteSections}
      activeSectionId={question.sectionId}
      currentId={question.id}
      onSelect={goToQuestion}
      onOpenInstructions={() => {
        setPaletteOpen(false);
        setInstructionsOpen(true);
      }}
      onSubmit={openSubmit}
    />
  );

  const meta = `${t('exam.attempt.qShort', { number: question.number })} · ${t(`exam.questionType.${question.type}`)} · ${markingText(t, question.type, question.marking)}`;

  return (
    <div className="flex h-dvh flex-col bg-background">
      <AttemptHeader
        seriesLabel={session.seriesLabel}
        testName={session.testName}
        deadlineAt={session.deadlineAt}
        serverOffsetMs={serverOffsetMs}
        onExpire={handleExpire}
        fullscreen={fullscreen}
      />
      {sections.length > 1 ? <SectionTabs sections={sectionTabs} activeId={question.sectionId} onSelect={goToSection} /> : null}

      <div className="flex min-h-0 flex-1">
        <main id="main" className="flex min-w-0 flex-1 flex-col">
          {!online || autosave.status === 'offline' ? <OfflineBanner /> : null}
          <SaveStatusLine status={autosave.status} lastSavedAt={autosave.lastSavedAt} meta={meta} />
          <div className="min-h-0 flex-1 overflow-y-auto">
            <div className="mx-auto max-w-3xl px-3 pb-6 lg:px-6">
              <QuestionView
                question={question}
                total={state.order.length}
                answer={answer}
                passage={passage}
                passageSiblings={passageSiblings}
                language={session.language}
                onSelect={(key) => dispatch({ type: 'select', questionId: question.id, key })}
                onNumeric={(text) => dispatch({ type: 'setNumeric', questionId: question.id, text })}
                onGotoQuestion={goToQuestion}
              />
            </div>
          </div>
          <AttemptActions
            canPrevious={state.currentIndex > 0}
            isLast={isLast}
            position={state.currentIndex + 1}
            total={state.order.length}
            onPrevious={() => goToIndex(state.currentIndex - 1)}
            onClear={() => dispatch({ type: 'clear', questionId: question.id })}
            onMarkNext={markAndNext}
            onSaveNext={saveAndNext}
            onOpenPalette={isDesktop ? undefined : () => setPaletteOpen(true)}
          />
        </main>

        {isDesktop ? (
          <aside aria-label={t('exam.palette.title')} className="w-80 shrink-0 overflow-y-auto border-l bg-card p-4">
            {palette}
          </aside>
        ) : null}
      </div>

      <Sheet open={paletteOpen && !isDesktop} onOpenChange={setPaletteOpen}>
        <SheetContent side="bottom" className="p-4 pb-[max(1rem,env(safe-area-inset-bottom))]">
          <SheetTitle className="pr-10 text-base font-bold">{t('exam.palette.title')}</SheetTitle>
          <SheetDescription className="sr-only">{t('exam.palette.description')}</SheetDescription>
          {palette}
        </SheetContent>
      </Sheet>

      <InstructionsDialog open={instructionsOpen} data={instructions} onClose={() => setInstructionsOpen(false)} />

      <SubmitDialog
        open={submitOpen && flow.forced === null}
        phase={flow.phase}
        error={flow.error}
        counts={totalCounts}
        total={state.order.length}
        deadlineAt={session.deadlineAt}
        serverOffsetMs={serverOffsetMs}
        unsynced={Object.keys(state.dirty).length}
        offline={!online}
        onConfirm={() => void submit('student')}
        onCancel={() => setSubmitOpen(false)}
      />

      <TabSwitchWarning open={warningOpen && flow.forced === null} count={tabSwitchCount} limit={session.tabSwitchLimit} onClose={() => setWarningOpen(false)} />

      <TimeUpOverlay reason={flow.forced} phase={flow.phase} error={flow.error} onRetry={() => {
          if (flow.forced) void submit(flow.forced);
        }}
      />
    </div>
  );
}
