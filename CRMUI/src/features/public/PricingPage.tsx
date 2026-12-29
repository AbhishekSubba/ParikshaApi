import { useTranslation } from 'react-i18next';
import { QueryState } from '@/components/common/QueryState';
import { Card } from '@/components/ui/card';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { PlanCard } from './components/PlanCard';
import { PlanCardSkeleton } from './components/PlanCardSkeleton';
import { usePricingPlans } from './queries';

const notes = ['pay', 'refund', 'batch'] as const;

export function PricingPage() {
  const { t } = useTranslation();
  const query = usePricingPlans();
  useDocumentTitle(t('public.pricing.title'));

  return (
    <div className="mx-auto max-w-6xl space-y-8 px-4 py-8">
      <div className="space-y-2 text-center">
        <h1 className="text-[34px] font-bold leading-[42px]">{t('public.pricing.title')}</h1>
        <p className="text-base text-muted-foreground">{t('public.pricing.subtitle')}</p>
      </div>

      <QueryState
        query={query}
        skeleton={
          <div className="grid gap-4 md:grid-cols-3">
            <PlanCardSkeleton />
            <PlanCardSkeleton />
            <PlanCardSkeleton />
          </div>
        }
      >
        {(plans) => (
          <ul aria-label={t('public.pricing.plansLabel')} className="grid items-stretch gap-4 md:grid-cols-3">
            {plans.map((plan) => (
              <li key={plan.id} className="flex">
                <PlanCard plan={plan} />
              </li>
            ))}
          </ul>
        )}
      </QueryState>

      <div className="grid gap-3 md:grid-cols-3">
        {notes.map((key) => (
          <Card key={key} className="p-4 sm:p-5">
            <h2 className="font-bold">{t(`public.pricing.${key}Title`)}</h2>
            <p className="mt-1.5 text-sm text-muted-foreground">{t(`public.pricing.${key}Text`)}</p>
          </Card>
        ))}
      </div>
    </div>
  );
}
