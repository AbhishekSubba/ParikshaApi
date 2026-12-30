import { Link, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ArrowLeft, Check, SearchX } from 'lucide-react';
import { isApiError } from '@/api/errors';
import { paths } from '@/app/paths';
import { EmptyState } from '@/components/common/EmptyState';
import { QueryState } from '@/components/common/QueryState';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card, CardHeader, CardTitle } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { getExamPreset } from '@/config/exams';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { formatNumber } from '@/lib/format';
import type { TestSeriesDetail } from '@/types';
import { BuyCard } from './components/BuyCard';
import { ExamPattern } from './components/ExamPattern';
import { SeriesFaq } from './components/SeriesFaq';
import { TestPreviewList } from './components/TestPreviewList';
import { useSeriesDetail } from './queries';

function DetailSkeleton() {
  return (
    <div aria-hidden="true" className="space-y-5">
      <div className="space-y-3">
        <Skeleton className="h-5 w-24 rounded-full" />
        <Skeleton className="h-9 w-3/4" />
        <Skeleton className="h-5 w-1/2" />
      </div>
      <div className="grid gap-6 lg:grid-cols-[1fr_20rem]">
        <Skeleton className="order-first h-72 rounded-2xl lg:order-last" />
        <div className="space-y-5">
          <Skeleton className="h-40 rounded-2xl" />
          <Skeleton className="h-64 rounded-2xl" />
        </div>
      </div>
    </div>
  );
}

function SeriesBody({ series }: { series: TestSeriesDetail }) {
  const { t } = useTranslation();
  const family = getExamPreset(series.exam).family;
  const languages = series.languages.map((code) => t(`exam.language.${code}`)).join(', ');

  return (
    <div className="space-y-6">
      <header className="space-y-2">
        <div className="flex flex-wrap items-center gap-2">
          <Badge tone="primary">{t(`exam.family.${family}`)}</Badge>
          <Badge tone={series.kind === 'previous-year' ? 'success' : 'neutral'}>{t(`public.series.kind.${series.kind}`)}</Badge>
          <span className="text-sm text-muted-foreground">{languages}</span>
        </div>
        <h1 className="text-3xl font-bold leading-tight">{series.name}</h1>
        <p className="max-w-2xl text-base text-muted-foreground">{series.tagline}</p>
        {series.kind === 'previous-year' ? null : (
          <p className="tabular text-sm text-muted-foreground">
            {t('public.seriesDetail.enrolled', { count: series.enrolled, formattedCount: formatNumber(series.enrolled) })}
          </p>
        )}
      </header>

      <div className="grid gap-6 lg:grid-cols-[1fr_20rem]">
        <aside className="order-first lg:order-last">
          <div className="lg:sticky lg:top-4">
            <BuyCard series={series} />
          </div>
        </aside>

        <div className="min-w-0 space-y-6">
          <Card>
            <CardHeader>
              <CardTitle>{t('public.seriesDetail.about')}</CardTitle>
              <p className="text-sm text-muted-foreground">{series.description}</p>
            </CardHeader>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>{t('public.seriesDetail.whatYouGet')}</CardTitle>
            </CardHeader>
            <ul className="space-y-2.5 px-4 pb-4 text-sm sm:px-5 sm:pb-5">
              {series.features.map((feature) => (
                <li key={feature} className="flex items-start gap-2">
                  <Check className="mt-0.5 size-4 shrink-0 text-success-text" aria-hidden="true" />
                  <span>{feature}</span>
                </li>
              ))}
            </ul>
          </Card>

          <TestPreviewList tests={series.tests} openToVisitors={series.kind === 'previous-year'} />
          <ExamPattern exam={series.exam} />
          {series.kind === 'previous-year' ? null : <SeriesFaq />}
        </div>
      </div>
    </div>
  );
}

export function SeriesDetailPage() {
  const { t } = useTranslation();
  const { slug } = useParams<{ slug: string }>();
  const query = useSeriesDetail(slug);
  useDocumentTitle(query.data?.name ?? t('public.series.title'));

  const notFound = query.isError && isApiError(query.error) && query.error.status === 404;

  return (
    <div className="mx-auto max-w-6xl space-y-4 px-4 py-6">
      <Button asChild variant="ghost" size="sm" className="-ml-3">
        <Link to={paths.seriesList}>
          <ArrowLeft aria-hidden="true" />
          {t('public.seriesDetail.back')}
        </Link>
      </Button>

      {notFound ? (
        <EmptyState
          icon={<SearchX />}
          title={t('public.seriesDetail.notFoundTitle')}
          description={t('public.seriesDetail.notFoundHelp')}
          action={
            <Button asChild>
              <Link to={paths.seriesList}>{t('public.seriesDetail.back')}</Link>
            </Button>
          }
        />
      ) : (
        <QueryState query={query} skeleton={<DetailSkeleton />}>
          {(series) => <SeriesBody series={series} />}
        </QueryState>
      )}
    </div>
  );
}
