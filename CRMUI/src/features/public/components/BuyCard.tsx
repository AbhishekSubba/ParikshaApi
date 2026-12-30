import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { CalendarClock, ClipboardList, Clock, Gift } from 'lucide-react';
import { paths } from '@/app/paths';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { SUPPORT_EMAIL } from '@/config/constants';
import { GuestNotice } from '@/features/guest/GuestNotice';
import { useAuth } from '@/hooks/useAuth';
import { formatDay, formatINR } from '@/lib/format';
import { isOpenNow } from '@/lib/seriesTests';
import type { TestSeriesDetail } from '@/types';
import { PriceBlock } from './PriceBlock';

/** The price and the ways in. Previous-year papers have no price: they are started from the list of tests. */
export function BuyCard({ series }: { series: TestSeriesDetail }) {
  const { t } = useTranslation();
  const { user } = useAuth();
  const isFree = series.kind === 'previous-year';
  const saving = series.mrp - series.price;
  const freeTest = series.tests.find((test) => test.isFree && isOpenNow(test));
  const loginState = { from: paths.seriesDetail(series.slug) };

  return (
    <div className="space-y-4">
      <Card className="space-y-4 p-5">
        <div className="space-y-1">
          <PriceBlock price={series.price} mrp={series.mrp} size="lg" />
          {isFree ? <p className="text-sm text-muted-foreground">{t('public.seriesDetail.freeForAll')}</p> : null}
          {saving > 0 ? <p className="text-sm font-semibold text-success-text">{t('public.seriesDetail.youSave', { amount: formatINR(saving) })}</p> : null}
        </div>

        <ul className="space-y-2 text-sm">
          <li className="flex items-center gap-2">
            <ClipboardList className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
            {t('public.seriesDetail.tests', { count: series.testCount })}
          </li>
          {isFree ? null : (
            <>
              <li className="flex items-center gap-2">
                <Gift className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
                {t('public.seriesDetail.freeTests', { count: series.freeTestCount })}
              </li>
              <li className="flex items-center gap-2">
                <Clock className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
                {t('public.seriesDetail.validity', { count: series.validityMonths })}
              </li>
            </>
          )}
          {series.startsAt ? (
            <li className="flex items-center gap-2">
              <CalendarClock className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
              {t('public.seriesDetail.startsOn', { when: formatDay(series.startsAt) })}
            </li>
          ) : null}
        </ul>

        {isFree ? null : (
          <>
            <div className="space-y-2">
              {user ? (
                <Button asChild size="lg" className="w-full">
                  <a href={`mailto:${SUPPORT_EMAIL}?subject=${encodeURIComponent(series.name)}`}>{t('public.seriesDetail.askToJoin')}</a>
                </Button>
              ) : (
                <Button asChild size="lg" className="w-full">
                  <Link to={paths.login} state={loginState}>
                    {t('public.seriesDetail.signInToJoin')}
                  </Link>
                </Button>
              )}
              {freeTest ? (
                <Button asChild size="lg" variant="secondary" className="w-full">
                  <Link to={user ? paths.student.instructions(freeTest.id) : paths.login} state={user ? undefined : { from: paths.student.instructions(freeTest.id) }}>
                    {t('public.seriesDetail.tryFree')}
                  </Link>
                </Button>
              ) : null}
            </div>
            <p className="text-xs text-muted-foreground">{t('public.seriesDetail.payLater')}</p>
          </>
        )}
      </Card>
      {isFree ? <GuestNotice /> : null}
    </div>
  );
}
