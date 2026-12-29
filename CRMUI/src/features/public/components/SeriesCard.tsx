import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { paths } from '@/app/paths';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { getExamPreset } from '@/config/exams';
import { formatDateTime, formatDay } from '@/lib/format';
import type { TestSeries } from '@/types';
import { PriceBlock } from './PriceBlock';

export function SeriesCard({ series }: { series: TestSeries }) {
  const { t } = useTranslation();
  const family = getExamPreset(series.exam).family;
  const headingId = `series-${series.id}`;
  const languages = series.languages.map((code) => t(`exam.language.${code}`)).join(', ');

  const timing = series.startsAt
    ? t('public.series.startsOn', { when: formatDay(series.startsAt) })
    : series.nextTestAt
      ? t('public.series.nextTest', { when: formatDateTime(series.nextTestAt) })
      : t('public.series.allOpen');

  return (
    <article aria-labelledby={headingId} className="flex h-full flex-col gap-2.5 rounded-2xl border bg-card p-4 text-foreground sm:p-5">
      <div className="flex items-center justify-between gap-2">
        <Badge tone="primary">{t(`exam.family.${family}`)}</Badge>
        <span className="text-xs text-muted-foreground">{languages}</span>
      </div>
      <h2 id={headingId} className="text-lg font-bold leading-6">
        {series.name}
      </h2>
      <p className="text-sm text-muted-foreground">{series.testSummary}</p>
      <p className="text-[13px] text-muted-foreground">{timing}</p>
      <PriceBlock price={series.price} mrp={series.mrp} className="mt-1" />
      <div className="mt-auto flex gap-2 pt-2">
        <Button asChild className="flex-1">
          <Link to={paths.seriesDetail(series.slug)}>
            {t('public.series.viewSeries')}
            <span className="sr-only">: {series.name}</span>
          </Link>
        </Button>
        <Button asChild variant="secondary">
          <Link to={paths.login} state={{ from: paths.seriesDetail(series.slug) }}>
            {t('public.series.freeSample')}
            <span className="sr-only">: {series.name}</span>
          </Link>
        </Button>
      </div>
    </article>
  );
}
