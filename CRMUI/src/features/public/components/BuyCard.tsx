import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { CalendarClock, ClipboardList, Clock, Gift } from 'lucide-react';
import { paths } from '@/app/paths';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { formatDay, formatINR } from '@/lib/format';
import type { TestSeriesDetail } from '@/types';
import { PriceBlock } from './PriceBlock';

export function BuyCard({ series }: { series: TestSeriesDetail }) {
  const { t } = useTranslation();
  const saving = series.mrp - series.price;
  // Payment arrives with the student app. Until then both buttons go through sign-in and come back here.
  const loginState = { from: paths.seriesDetail(series.slug) };

  return (
    <Card className="space-y-4 p-5">
      <div className="space-y-1">
        <PriceBlock price={series.price} mrp={series.mrp} size="lg" />
        {saving > 0 ? <p className="text-sm font-semibold text-success-text">{t('public.seriesDetail.youSave', { amount: formatINR(saving) })}</p> : null}
      </div>

      <ul className="space-y-2 text-sm">
        <li className="flex items-center gap-2">
          <ClipboardList className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
          {t('public.seriesDetail.tests', { count: series.testCount })}
        </li>
        <li className="flex items-center gap-2">
          <Gift className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
          {t('public.seriesDetail.freeTests', { count: series.freeTestCount })}
        </li>
        <li className="flex items-center gap-2">
          <Clock className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
          {t('public.seriesDetail.validity', { count: series.validityMonths })}
        </li>
        {series.startsAt ? (
          <li className="flex items-center gap-2">
            <CalendarClock className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
            {t('public.seriesDetail.startsOn', { when: formatDay(series.startsAt) })}
          </li>
        ) : null}
      </ul>

      <div className="space-y-2">
        <Button asChild size="lg" className="w-full">
          <Link to={paths.login} state={loginState}>
            {t('public.seriesDetail.buy')}
          </Link>
        </Button>
        <Button asChild size="lg" variant="secondary" className="w-full">
          <Link to={paths.login} state={loginState}>
            {t('public.seriesDetail.tryFree')}
          </Link>
        </Button>
      </div>
      <p className="text-xs text-muted-foreground">{t('public.seriesDetail.priceNote')}</p>
    </Card>
  );
}
