import { useTranslation } from 'react-i18next';
import { PaletteDot } from '@/components/exam/PaletteDot';
import { Badge } from '@/components/ui/badge';
import { Card } from '@/components/ui/card';
import { formatNumber } from '@/lib/format';
import type { PaletteStatus } from '@/types';

/** A made-up result, only to show what a student gets. The dots follow the real palette shapes. */
const sampleDots: PaletteStatus[] = [
  'answered', 'answered', 'answered', 'not-answered', 'answered', 'answered', 'answered-marked', 'answered', 'answered', 'marked',
  'answered', 'answered', 'not-answered', 'answered', 'answered', 'answered', 'answered', 'not-answered', 'answered', 'answered',
  'answered', 'not-visited', 'answered', 'answered', 'not-answered', 'answered', 'answered', 'answered', 'not-visited', 'answered',
];

export function SampleResultCard() {
  const { t } = useTranslation();

  return (
    <Card className="w-full max-w-md space-y-3.5 p-5 shadow-lg" aria-label={t('public.landing.sampleAria')} role="group">
      <div className="flex items-center justify-between gap-2">
        <p className="font-bold">{t('public.landing.sampleTitle')}</p>
        <Badge tone="success">{t('public.landing.sampleBadge')}</Badge>
      </div>
      <div className="flex gap-2.5">
        <div className="flex-1 rounded-xl bg-muted p-3">
          <p className="text-xs text-muted-foreground">{t('public.landing.sampleScore')}</p>
          <p className="tabular text-[26px] font-bold leading-8">
            194<span className="text-sm font-normal text-muted-foreground"> / 300</span>
          </p>
        </div>
        <div className="flex-1 rounded-xl bg-muted p-3">
          <p className="text-xs text-muted-foreground">{t('public.landing.sampleRank')}</p>
          <p className="tabular text-[26px] font-bold leading-8">{formatNumber(1284)}</p>
        </div>
      </div>
      <div aria-hidden="true" className="grid grid-cols-10 gap-1.5">
        {sampleDots.map((status, index) => (
          <PaletteDot key={index} status={status} className="size-auto aspect-square w-full max-w-7" />
        ))}
      </div>
      <p className="text-[13px] text-muted-foreground">{t('public.landing.sampleWeakest')}</p>
    </Card>
  );
}
