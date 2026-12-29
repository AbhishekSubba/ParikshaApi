import { useTranslation } from 'react-i18next';
import { Plus, Ticket } from 'lucide-react';
import { EmptyState } from '@/components/common/EmptyState';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { formatDate, formatINR, formatNumber } from '@/lib/format';
import type { AdminSeries, Coupon } from '@/types';
import { todayInIndia } from '../../lib/today';

export interface CouponListProps {
  series: AdminSeries;
  onNew: () => void;
}

/** The coupons of the series chosen in the table. */
export function CouponList({ series, onNew }: CouponListProps) {
  const { t } = useTranslation();
  const today = todayInIndia();

  const discountText = (coupon: Coupon): string =>
    coupon.percentOff !== undefined ? t('admin.series.coupon.percentOff', { value: coupon.percentOff }) : t('admin.series.coupon.amountOff', { value: formatINR(coupon.amountOff ?? 0) });

  return (
    <Card className="space-y-3 p-4 sm:p-5" aria-labelledby="coupons-title">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div className="min-w-0">
          <h2 id="coupons-title" className="text-base font-bold">
            {t('admin.series.coupons')}
          </h2>
          <p className="truncate text-sm text-muted-foreground">{series.name}</p>
        </div>
        <Button variant="secondary" size="sm" onClick={onNew}>
          <Plus aria-hidden="true" />
          {t('admin.series.coupon.new')}
        </Button>
      </div>

      {series.coupons.length === 0 ? (
        <EmptyState icon={<Ticket />} title={t('admin.series.coupon.noneTitle')} description={t('admin.series.coupon.noneText')} className="py-6" />
      ) : (
        <ul className="divide-y rounded-xl border">
          {series.coupons.map((coupon) => {
            const ended = coupon.endsOn !== undefined && coupon.endsOn < today;
            return (
              <li key={coupon.code} className="flex flex-wrap items-center justify-between gap-x-3 gap-y-1 px-3 py-2.5">
                <span className="tabular font-bold tracking-wide">{coupon.code}</span>
                <span className="text-sm text-muted-foreground">
                  {discountText(coupon)} · {t('admin.series.coupon.used', { count: coupon.used, formatted: formatNumber(coupon.used) })}
                  {coupon.endsOn ? ` · ${t(ended ? 'admin.series.coupon.ended' : 'admin.series.coupon.ends', { date: formatDate(coupon.endsOn) })}` : ''}
                </span>
              </li>
            );
          })}
        </ul>
      )}
    </Card>
  );
}
