import { useTranslation } from 'react-i18next';
import { formatINR } from '@/lib/format';
import { discountPercent } from '@/lib/pricing';
import { cn } from '@/lib/cn';

export interface PriceBlockProps {
  price: number;
  mrp: number;
  size?: 'md' | 'lg';
  className?: string;
}

/** Selling price, struck-out MRP and the percent saved. Screen readers hear the labels, not just the numbers. */
export function PriceBlock({ price, mrp, size = 'md', className }: PriceBlockProps) {
  const { t } = useTranslation();
  const percent = discountPercent(mrp, price);

  return (
    <p className={cn('flex flex-wrap items-baseline gap-x-3 gap-y-1', className)}>
      <span className={cn('tabular font-bold', size === 'lg' ? 'text-3xl' : 'text-2xl')}>
        <span className="sr-only">{t('public.series.price')}: </span>
        {price === 0 ? t('public.series.free') : formatINR(price)}
      </span>
      {percent > 0 ? (
        <>
          <del className="tabular text-sm text-muted-foreground">
            <span className="sr-only">{t('public.series.mrp')}: </span>
            {formatINR(mrp)}
          </del>
          <span className="text-xs font-bold text-success-text">{t('public.series.off', { percent })}</span>
        </>
      ) : null}
    </p>
  );
}
