import { useTranslation } from 'react-i18next';
import { AlertCircle, Check, Clock } from 'lucide-react';
import { Badge } from '@/components/ui/badge';
import type { FeeStatus } from '@/types';

/** A student's fee standing. The words and the symbol carry the meaning, so the colour never has to. */
export function FeeStatusBadge({ status }: { status: FeeStatus }) {
  const { t } = useTranslation();
  const label = t(`crm.fees.status.${status}`);
  switch (status) {
    case 'overdue':
      return (
        <Badge tone="destructive">
          <AlertCircle className="size-3" aria-hidden="true" />
          {label}
        </Badge>
      );
    case 'due-soon':
      return (
        <Badge tone="warning">
          <Clock className="size-3" aria-hidden="true" />
          {label}
        </Badge>
      );
    case 'paid-in-full':
      return (
        <Badge tone="success">
          <Check className="size-3" aria-hidden="true" />
          {label}
        </Badge>
      );
    case 'on-track':
      return <Badge tone="neutral">{label}</Badge>;
  }
}
