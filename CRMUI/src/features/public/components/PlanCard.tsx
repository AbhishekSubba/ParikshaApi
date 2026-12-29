import { Link } from 'react-router-dom';
import { Check } from 'lucide-react';
import { paths } from '@/app/paths';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { formatINR } from '@/lib/format';
import { cn } from '@/lib/cn';
import type { PricingPlan } from '@/types';

export function PlanCard({ plan }: { plan: PricingPlan }) {
  const headingId = `plan-${plan.id}`;
  const buttonTo = plan.action === 'browse' ? paths.seriesList : paths.login;

  return (
    <section
      aria-labelledby={headingId}
      className={cn(
        'flex w-full flex-col gap-3.5 rounded-2xl bg-card p-5 text-foreground sm:p-6',
        plan.highlighted ? 'border-2 border-primary shadow-lg' : 'border',
      )}
    >
      <div className="flex items-center justify-between gap-2">
        <h2 id={headingId} className="text-lg font-bold">
          {plan.name}
        </h2>
        <Badge tone={plan.highlighted ? 'primary' : 'neutral'}>{plan.tag}</Badge>
      </div>
      <p className="text-sm text-muted-foreground">{plan.summary}</p>
      <p className="flex items-baseline gap-2">
        <span className="tabular text-4xl font-bold">{formatINR(plan.price)}</span>
        <span className="text-sm text-muted-foreground">{plan.priceNote}</span>
      </p>
      <ul className="flex flex-col gap-2.5 text-sm">
        {plan.features.map((feature) => (
          <li key={feature} className="flex items-start gap-2">
            <Check className="mt-0.5 size-4 shrink-0 text-success-text" aria-hidden="true" />
            <span>{feature}</span>
          </li>
        ))}
      </ul>
      <Button asChild size="lg" variant={plan.highlighted ? 'primary' : 'secondary'} className="mt-auto w-full">
        <Link to={buttonTo} state={plan.action === 'buy' ? { from: paths.pricing } : undefined}>
          {plan.cta}
          <span className="sr-only">: {plan.name}</span>
        </Link>
      </Button>
    </section>
  );
}
