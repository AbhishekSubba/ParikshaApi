import { Link, Navigate, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { isApiError } from '@/api/errors';
import { paths } from '@/app/paths';
import { ErrorState } from '@/components/common/ErrorState';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { useExitPath } from '@/hooks/useExitPath';
import { AttemptRunner } from './AttemptRunner';
import { useAttemptSession } from './queries';

function AttemptSkeleton() {
  const { t } = useTranslation();
  return (
    <div role="status" aria-label={t('common.loading')} className="flex h-dvh flex-col bg-background">
      <div aria-hidden="true" className="flex h-14 items-center gap-3 border-b bg-card px-3">
        <Skeleton className="size-7 rounded-lg" />
        <Skeleton className="h-8 flex-1 rounded-lg" />
        <Skeleton className="h-9 w-24 rounded-xl" />
      </div>
      <div aria-hidden="true" className="flex-1 space-y-4 p-4">
        <Skeleton className="h-6 w-40 rounded-lg" />
        <Skeleton className="h-28 rounded-2xl" />
        <Skeleton className="h-14 rounded-xl" />
        <Skeleton className="h-14 rounded-xl" />
        <Skeleton className="h-14 rounded-xl" />
        <Skeleton className="h-14 rounded-xl" />
      </div>
    </div>
  );
}

/**
 * The route for a running test. It reads the paper once and hands it to the runner, which keeps its own copy.
 * A test that was already submitted (for example by the clock while the student was away) goes to the result.
 */
export function AttemptPage() {
  const { t } = useTranslation();
  const { attemptId } = useParams<{ attemptId: string }>();
  const exit = useExitPath();
  const query = useAttemptSession(attemptId);
  useDocumentTitle(t('exam.attempt.pageTitle'));

  if (!attemptId) return <Navigate to={exit} replace />;

  if (query.isPending) return <AttemptSkeleton />;

  if (query.isError) {
    if (isApiError(query.error) && query.error.status === 409) {
      return <Navigate to={paths.student.result(attemptId)} replace />;
    }
    return (
      <div className="flex min-h-dvh flex-col items-center justify-center gap-2 bg-background p-4">
        <ErrorState error={query.error} title={t('exam.attempt.loadError')} onRetry={() => void query.refetch()} />
        <Button asChild variant="ghost">
          <Link to={exit}>{t('exam.instructions.back')}</Link>
        </Button>
      </div>
    );
  }

  return <AttemptRunner key={query.data.attemptId} session={query.data} receivedAtMs={query.dataUpdatedAt} />;
}
