import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { BookOpen, IndianRupee, Receipt } from 'lucide-react';
import { toast } from 'sonner';
import { paths } from '@/app/paths';
import { EmptyState } from '@/components/common/EmptyState';
import { PageHeader } from '@/components/common/PageHeader';
import { QueryState } from '@/components/common/QueryState';
import { StatCard } from '@/components/common/StatCard';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { formatINR } from '@/lib/format';
import { PaymentCard } from './components/PaymentCard';
import { useEnrolledSeries, usePayments } from './queries';

function ListSkeleton() {
  return (
    <div aria-hidden="true" className="space-y-3">
      {Array.from({ length: 3 }, (_, index) => (
        <Skeleton key={index} className="h-28 rounded-2xl" />
      ))}
    </div>
  );
}

export function PaymentsPage() {
  const { t } = useTranslation();
  const payments = usePayments();
  const series = useEnrolledSeries();
  useDocumentTitle(t('student.payments.title'));

  const totalPaid = payments.data?.filter((payment) => payment.status === 'paid').reduce((sum, payment) => sum + payment.amount, 0);

  return (
    <div className="space-y-4">
      <PageHeader title={t('student.payments.title')} />

      <div className="grid gap-3 sm:grid-cols-2">
        <StatCard
          label={t('student.payments.totalPaid')}
          value={totalPaid === undefined ? '–' : formatINR(totalPaid)}
          hint={t('student.payments.totalPaidHint')}
          icon={<IndianRupee />}
          isLoading={payments.isPending}
        />
        <StatCard
          label={t('student.payments.activeSeries')}
          value={series.data ? String(series.data.length) : '–'}
          hint={t('student.payments.activeSeriesHint')}
          icon={<BookOpen />}
          isLoading={series.isPending}
        />
      </div>

      <section aria-labelledby="payment-history" className="space-y-3">
        <h2 id="payment-history" className="text-base font-bold">
          {t('student.payments.history')}
        </h2>
        <QueryState
          query={payments}
          skeleton={<ListSkeleton />}
          isEmpty={(items) => items.length === 0}
          empty={
            <Card>
              <EmptyState
                icon={<Receipt />}
                title={t('student.payments.emptyTitle')}
                description={t('student.payments.emptyText')}
                action={
                  <Button asChild>
                    <Link to={paths.seriesList}>{t('student.payments.browse')}</Link>
                  </Button>
                }
              />
            </Card>
          }
        >
          {(items) => (
            <ul className="space-y-3">
              {items.map((payment) => (
                <li key={payment.id}>
                  <PaymentCard payment={payment} onDownload={() => toast.info(t('student.payments.demoDownload'))} />
                </li>
              ))}
            </ul>
          )}
        </QueryState>
      </section>

      <p className="text-sm text-muted-foreground">{t('student.payments.help')}</p>
    </div>
  );
}
