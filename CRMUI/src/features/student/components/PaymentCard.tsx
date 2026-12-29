import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Check, Clock, Undo2, X } from 'lucide-react';
import { paths } from '@/app/paths';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { formatDate, formatINR } from '@/lib/format';
import type { Payment, PaymentStatus } from '@/types';

const statusBadge = {
  paid: { tone: 'success', Icon: Check },
  failed: { tone: 'destructive', Icon: X },
  refunded: { tone: 'neutral', Icon: Undo2 },
  pending: { tone: 'warning', Icon: Clock },
} as const satisfies Record<PaymentStatus, { tone: 'success' | 'destructive' | 'neutral' | 'warning'; Icon: typeof Check }>;

export interface PaymentCardProps {
  payment: Payment;
  /** Called for the invoice and credit-note buttons. The demo build shows a message instead of a file. */
  onDownload: () => void;
}

function Action({ payment, onDownload }: PaymentCardProps) {
  const { t } = useTranslation();

  if (payment.status === 'paid') {
    return (
      <Button variant="link" onClick={onDownload}>
        {t('student.payments.downloadInvoice')}
        <span className="sr-only">: {payment.title}</span>
      </Button>
    );
  }
  if (payment.status === 'refunded') {
    return (
      <Button variant="link" onClick={onDownload}>
        {t('student.payments.downloadCredit')}
        <span className="sr-only">: {payment.title}</span>
      </Button>
    );
  }
  if (payment.status === 'failed' && payment.seriesSlug) {
    return (
      <Button asChild variant="link">
        <Link to={paths.seriesDetail(payment.seriesSlug)}>
          {t('student.payments.tryAgain')}
          <span className="sr-only">: {payment.title}</span>
        </Link>
      </Button>
    );
  }
  return null;
}

export function PaymentCard({ payment, onDownload }: PaymentCardProps) {
  const { t } = useTranslation();
  const { tone, Icon } = statusBadge[payment.status];

  return (
    <article className="space-y-2 rounded-2xl border bg-card p-4 text-foreground sm:p-5">
      <div className="flex flex-wrap items-start justify-between gap-x-4 gap-y-1">
        <div className="min-w-0">
          <h3 className="font-bold">{payment.title}</h3>
          <p className="text-sm text-muted-foreground">
            {formatDate(payment.paidAt)} · {payment.method}
          </p>
        </div>
        <p className="tabular text-lg font-bold">{formatINR(payment.amount)}</p>
      </div>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <Badge tone={tone}>
          <Icon className="size-3" aria-hidden="true" />
          {t(`student.payments.status.${payment.status}`)}
        </Badge>
        <Action payment={payment} onDownload={onDownload} />
      </div>
      {payment.note ? <p className="text-sm text-muted-foreground">{payment.note}</p> : null}
    </article>
  );
}
