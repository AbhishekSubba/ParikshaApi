import { useTranslation } from 'react-i18next';
import { Badge } from '@/components/ui/badge';
import { Card, CardDescription, CardHeader, CardTitle } from '@/components/ui/card';
import { formatDateTime } from '@/lib/format';
import type { SeriesTestPreview } from '@/types';

export function TestPreviewList({ tests }: { tests: SeriesTestPreview[] }) {
  const { t } = useTranslation();
  const now = Date.now();

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t('public.seriesDetail.testsTitle')}</CardTitle>
        <CardDescription>{t('public.seriesDetail.testsHint')}</CardDescription>
      </CardHeader>
      <ul className="divide-y border-t">
        {tests.map((test) => {
          const isOpen = new Date(test.opensAt).getTime() <= now;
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
              <p className="w-full text-sm font-semibold sm:w-44 sm:text-right">
                {isOpen ? t('public.seriesDetail.openNow') : t('public.seriesDetail.opens', { when: formatDateTime(test.opensAt) })}
              </p>
            </li>
          );
        })}
      </ul>
    </Card>
  );
}
