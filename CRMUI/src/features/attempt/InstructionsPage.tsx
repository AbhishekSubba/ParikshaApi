import { useState } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowLeft, CheckCircle2, Lock, PlayCircle } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage, isApiError } from '@/api/errors';
import { paths } from '@/app/paths';
import { Logo } from '@/components/common/Logo';
import { QueryState } from '@/components/common/QueryState';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Checkbox } from '@/components/ui/checkbox';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { Skeleton } from '@/components/ui/skeleton';
import { env } from '@/config/env';
import { GuestNotice } from '@/features/guest/GuestNotice';
import { useGuest } from '@/features/guest/queries';
import { useProfile } from '@/features/student/queries';
import { useAuth } from '@/hooks/useAuth';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { useExitPath } from '@/hooks/useExitPath';
import { formatDateTime } from '@/lib/format';
import type { QuestionLanguage, TestBrief } from '@/types';
import { InstructionsBody } from './components/InstructionsBody';
import { instructionsFromBrief } from './lib/instructionsData';
import { useOpenTestForDemo, useStartAttempt, useTestBrief } from './queries';

function InstructionsSkeleton() {
  return (
    <div aria-hidden="true" className="space-y-3">
      <Skeleton className="h-8 w-2/3 rounded-lg" />
      <Skeleton className="h-24 rounded-2xl" />
      <Skeleton className="h-40 rounded-2xl" />
      <Skeleton className="h-48 rounded-2xl" />
    </div>
  );
}

/** Already taken: there is nothing to start, only the result to open. */
function FinishedCard({ attemptId }: { attemptId: string | undefined }) {
  const { t } = useTranslation();
  return (
    <Card className="flex flex-col gap-3 p-4 sm:flex-row sm:items-center sm:p-5">
      <p className="flex flex-1 items-start gap-2.5 text-sm font-medium">
        <CheckCircle2 className="mt-0.5 size-5 shrink-0 text-success-text" aria-hidden="true" />
        {t('exam.instructions.finished')}
      </p>
      {attemptId ? (
        <Button asChild size="lg">
          <Link to={paths.student.result(attemptId)}>{t('exam.instructions.viewResult')}</Link>
        </Button>
      ) : null}
    </Card>
  );
}

/** Started earlier and not submitted: the clock has been running since then, so the only choice is to go on. */
function ResumeCard({ attemptId }: { attemptId: string }) {
  const { t } = useTranslation();
  return (
    <Card className="flex flex-col gap-3 p-4 sm:p-5">
      <p className="text-sm">{t('exam.instructions.resumeNote')}</p>
      <Button asChild size="lg">
        <Link to={paths.student.attempt(attemptId)}>
          <PlayCircle aria-hidden="true" />
          {t('exam.instructions.resume')}
        </Link>
      </Button>
    </Card>
  );
}

/** The test cannot be started, and why. A test that has not opened yet can be opened early on the demo. */
function CannotStartCard({ brief }: { brief: TestBrief }) {
  const { t } = useTranslation();
  const { user } = useAuth();
  const location = useLocation();
  if (brief.reason === 'not_open_yet') return <NotOpenCard brief={brief} />;
  const needsSignIn = !user && brief.reason === 'not_entitled';

  return (
    <Card className="flex flex-col gap-3 p-4 sm:p-5">
      <p className="flex items-start gap-2.5 text-sm font-medium">
        <Lock className="mt-0.5 size-5 shrink-0 text-muted-foreground" aria-hidden="true" />
        {t(needsSignIn ? 'exam.instructions.cannot.signIn' : `exam.instructions.cannot.${brief.reason}`, { defaultValue: t('exam.instructions.cannot.other') })}
      </p>
      <Button asChild size="lg">
        {needsSignIn ? (
          <Link to={paths.login} state={{ from: location.pathname }}>
            {t('guest.signIn')}
          </Link>
        ) : (
          <Link to={paths.seriesList}>{t('exam.instructions.cannot.browse')}</Link>
        )}
      </Button>
    </Card>
  );
}

/** The test has not opened. The button is off, and on the demo it can be opened early. */
function NotOpenCard({ brief }: { brief: TestBrief }) {
  const { t } = useTranslation();
  const open = useOpenTestForDemo(brief.testId);

  return (
    <Card className="flex flex-col gap-3 p-4 sm:p-5">
      <p className="flex items-start gap-2.5 text-sm">
        <Lock className="mt-0.5 size-5 shrink-0 text-muted-foreground" aria-hidden="true" />
        <span>
          <strong>{t('exam.instructions.notOpen')}</strong> {t('exam.instructions.opensAt', { when: formatDateTime(brief.opensAt) })}
        </span>
      </p>
      <Button size="lg" disabled>
        {t('exam.instructions.start')}
      </Button>
      {env.useMockApi ? (
        <Button
          variant="secondary"
          loading={open.isPending}
          onClick={() => open.mutate(undefined, { onError: (error) => toast.error(errorMessage(error)) })}
        >
          {t('exam.instructions.demoOpen')}
        </Button>
      ) : null}
    </Card>
  );
}

/** Pick the language, tick the box, start. The tick is the student saying they have read the rules above. */
function StartCard({ brief }: { brief: TestBrief }) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { user } = useAuth();
  const profile = useProfile(Boolean(user));
  const guest = useGuest();
  const noPapersLeft = !user && guest.data !== undefined && guest.data.used >= guest.data.limit;
  const start = useStartAttempt(brief.testId);
  const [agreed, setAgreed] = useState(false);
  const [picked, setPicked] = useState<QuestionLanguage | undefined>(undefined);

  const preferred = profile.data?.preferences.questionLanguage;
  const fallback = brief.languages[0] ?? 'en';
  const language: QuestionLanguage = picked ?? (preferred && brief.languages.includes(preferred) ? preferred : fallback);

  const begin = (): void => {
    start.mutate(language, {
      onSuccess: ({ attemptId }) => {
        // One more paper counts for this browser.
        void guest.refetch();
        navigate(paths.student.attempt(attemptId));
      },
      onError: (error) => {
        if (isApiError(error) && error.code === 'GUEST_LIMIT_REACHED') void guest.refetch();
        toast.error(errorMessage(error));
      },
    });
  };

  if (noPapersLeft) return null;

  return (
    <Card className="flex flex-col gap-4 p-4 sm:p-5">
      {brief.languages.length > 1 ? (
        <div className="space-y-1.5">
          <Label htmlFor="paper-language">{t('exam.instructions.language')}</Label>
          <Select id="paper-language" value={language} onChange={(event) => setPicked(event.target.value === 'hi' ? 'hi' : 'en')}>
            {brief.languages.map((code) => (
              <option key={code} value={code}>
                {t(`exam.language.${code}`)}
              </option>
            ))}
          </Select>
          <p className="text-xs text-muted-foreground">{t('exam.instructions.languageNote')}</p>
        </div>
      ) : (
        <p className="text-sm text-muted-foreground">{t('exam.instructions.languageOnly', { language: t(`exam.language.${fallback}`) })}</p>
      )}

      <div className="flex items-start gap-3">
        <Checkbox id="agree" checked={agreed} onChange={(event) => setAgreed(event.target.checked)} className="mt-0.5" />
        <Label htmlFor="agree" className="cursor-pointer font-medium">
          {t('exam.instructions.agree')}
        </Label>
      </div>

      <Button size="lg" disabled={!agreed} loading={start.isPending} onClick={begin}>
        {start.isPending ? t('exam.instructions.starting') : t('exam.instructions.start')}
      </Button>
    </Card>
  );
}

function InstructionsContent({ brief }: { brief: TestBrief }) {
  const { t } = useTranslation();

  return (
    <div className="space-y-3">
      <div>
        <p className="text-sm text-muted-foreground">{brief.seriesLabel}</p>
        <h1 className="text-2xl font-bold leading-8">{brief.name}</h1>
        <p className="mt-1 text-sm text-muted-foreground">{t('exam.instructions.intro')}</p>
      </div>

      <InstructionsBody data={instructionsFromBrief(brief)} />
      <GuestNotice />

      {brief.finished ? (
        <FinishedCard attemptId={brief.attemptId} />
      ) : brief.attemptId ? (
        <ResumeCard attemptId={brief.attemptId} />
      ) : brief.canStart ? (
        <StartCard brief={brief} />
      ) : (
        <CannotStartCard brief={brief} />
      )}
    </div>
  );
}

/**
 * The page before a test: what the rules are, then one clear way forward.
 * It has its own slim header and no app tabs, so the student does not wander off just before the start.
 */
export function InstructionsPage() {
  const { t } = useTranslation();
  const { testId } = useParams<{ testId: string }>();
  const { user } = useAuth();
  const exit = useExitPath();
  const query = useTestBrief(testId);
  useDocumentTitle(query.data?.name ?? t('exam.instructions.title'));

  return (
    <div className="min-h-dvh bg-background">
      <header className="sticky top-0 z-30 border-b bg-card">
        <div className="mx-auto flex max-w-2xl items-center gap-2 px-4 py-2">
          <Logo to={user ? paths.student.dashboard : paths.landing} />
          <Button asChild variant="ghost" className="ml-auto">
            <Link to={exit}>
              <ArrowLeft aria-hidden="true" />
              {t('exam.instructions.back')}
            </Link>
          </Button>
        </div>
      </header>

      <main id="main" className="mx-auto max-w-2xl px-4 pb-16 pt-5">
        <QueryState query={query} skeleton={<InstructionsSkeleton />}>
          {(brief) => <InstructionsContent brief={brief} />}
        </QueryState>
      </main>
    </div>
  );
}
