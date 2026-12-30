import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { paths } from '@/app/paths';
import { Badge } from '@/components/ui/badge';
import { Card, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/hooks/useAuth';
import { formatDateTime } from '@/lib/format';
import { hasClosed, isOpenNow } from '@/lib/seriesTests';
import type { SeriesTestPreview } from '@/types';

export interface TestPreviewListProps {
  tests: SeriesTestPreview[];
  /** Previous-year papers, which a visitor can start without signing in. */
  openToVisitors: boolean;
}

export function TestPreviewList({ tests, openToVisitors }: TestPreviewListProps) {
  const { t } = useTranslation();
  const { user } = useAuth();
  const canTake = !user || user.role === 'student';

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t('public.seriesDetail.testsTitle')}</CardTitle>
        <CardDescription>{t('public.seriesDetail.testsHint')}</CardDescription>
      </CardHeader>
      <ul className="divide-y border-t">
        {tests.map((test) => {
          const isOpen = isOpenNow(test);
          const start = paths.student.instructions(test.id);
          const direct = Boolean(user) || openToVisitors;
          return (
            <li key={test.id} className="flex flex-wrap items-center gap-x-4 gap-y-1 px-4 py-3 sm:px-5">
              <div className="min-w-0 flex-1 basis-52">
                <p className="flex flex-wrap items-center gap-2 font-semibold">
                  {test.name}
                  {test.isFree ? <Badge tone="success">{t('public.seriesDetail.free')}</Badge> : null}
                </p>
                <p className="text-sm text-muted-foreground">{t(`public.seriesDetail.kind.${test.kind}`)}</p>
              </div>
              <p className="tabular text-sm text-muted-foreground">
                {t('public.seriesDetail.questions', { count: test.questionCount })} · {t('public.seriesDetail.minutes', { count: test.durationMinutes })}
              </p>
              {isOpen && test.isFree && canTake ? (
                <Button asChild size="sm" className="min-h-11">
                  <Link to={direct ? start : paths.login} state={direct ? undefined : { from: start }}>
                    {t('public.seriesDetail.start')}
                    <span className="sr-only">: {test.name}</span>
                  </Link>
                </Button>
              ) : (
                <p className="w-full text-sm font-semibold sm:w-44 sm:text-right">
                  {isOpen ? t('public.seriesDetail.openNow') : hasClosed(test) ? t('public.seriesDetail.closed') : t('public.seriesDetail.opens', { when: formatDateTime(test.opensAt) })}
                </p>
              )}
            </li>
          );
        })}
      </ul>
    </Card>
  );
}
