import { isRouteErrorResponse, useRouteError } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { NotFound } from './NotFound';
import { ErrorState } from './ErrorState';

/** Shown when a screen crashes while drawing. A missing page gets the friendlier "not found" screen. */
export function RouteError() {
  const { t } = useTranslation();
  const error = useRouteError();

  if (isRouteErrorResponse(error) && error.status === 404) {
    return <NotFound />;
  }

  return (
    <main id="main" className="mx-auto max-w-md py-16">
      <ErrorState title={t('common.errorTitle')} onRetry={() => window.location.reload()} />
    </main>
  );
}
