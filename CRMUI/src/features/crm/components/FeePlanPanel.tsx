import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { AlertCircle, Check, MessageCircle, X } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { QueryState } from '@/components/common/QueryState';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { cn } from '@/lib/cn';
import { formatDate, formatINR } from '@/lib/format';
import { daysBetween, todayIst } from '@/lib/ist';
import type { FeePlan, Instalment } from '@/types';
import { useFeePlan, useSendFeeReminder } from '../queries';
import { FeeStatusBadge } from './FeeStatusBadge';
import { RecordPaymentDialog } from './RecordPaymentDialog';

function InstalmentRow({ item, today }: { item: Instalment; today: string }) {
  const { t } = useTranslation();
  const late = item.status === 'overdue' ? Math.max(1, daysBetween(item.dueOn, today)) : 0;
  const partly = item.status !== 'paid' && item.paidAmount > 0;
  const detail =
    item.status === 'paid'
      ? t('crm.fees.paidOnReceipt', { date: item.paidOn ? formatDate(item.paidOn) : '', receipts: item.receiptNos.join(', ') })
      : item.status === 'overdue'
        ? t('crm.fees.wasDue', { date: formatDate(item.dueOn), count: late })
        : t('crm.fees.dueOn', { date: formatDate(item.dueOn) });
  return (
    <li className={cn('flex items-start gap-3 rounded-xl border p-2.5', item.status === 'overdue' && 'border-destructive bg-destructive-soft')}>
      <span
        aria-hidden="true"
        className={cn(
          'flex size-8 shrink-0 items-center justify-center rounded-full text-sm font-bold',
          item.status === 'paid' && 'bg-success-soft text-success-text',
          item.status === 'overdue' && 'bg-destructive-soft text-destructive-text',
          item.status !== 'paid' && item.status !== 'overdue' && 'bg-muted text-foreground',
        )}
      >
        {item.status === 'paid' ? <Check className="size-4" /> : item.status === 'overdue' ? <AlertCircle className="size-4" /> : item.no}
      </span>
      <div className="min-w-0 flex-1">
        <p className="text-sm font-semibold">{t('crm.fees.instalmentLine', { no: item.no, amount: formatINR(item.amount) })}</p>
        <p className="text-xs text-muted-foreground">{detail}</p>
        {partly ? <p className="text-xs font-semibold text-warning-text">{t('crm.fees.partPaid', { paid: formatINR(item.paidAmount), amount: formatINR(item.amount) })}</p> : null}
      </div>
      <span className="shrink-0 text-xs font-semibold text-muted-foreground">{t(`crm.fees.instalmentStatus.${item.status}`)}</span>
    </li>
  );
}

function PlanBody({ plan, canCollect, canRemind }: { plan: FeePlan; canCollect: boolean; canRemind: boolean }) {
  const { t } = useTranslation();
  const remind = useSendFeeReminder();
  const [recordOpen, setRecordOpen] = useState(false);
  const today = todayIst();

  function sendReminder(): void {
    remind.mutate(plan.studentId, {
      onSuccess: (result) => toast.success(t('crm.fees.reminderSent', { name: result.studentName }), { description: result.message }),
      onError: (error) => toast.error(errorMessage(error)),
    });
  }

  return (
    <div className="space-y-3">
      <div className="flex items-start justify-between gap-2">
        <div className="min-w-0">
          <h2 className="break-words text-base font-bold">{plan.studentName}</h2>
          <p className="text-xs text-muted-foreground">{t('crm.fees.planSub', { batch: plan.batchName, fee: formatINR(plan.totalFee) })}</p>
        </div>
        <FeeStatusBadge status={plan.status} />
      </div>
      <ol className="space-y-2" aria-label={t('crm.fees.instalmentsLabel')}>
        {plan.instalments.map((item) => (
          <InstalmentRow key={item.no} item={item} today={today} />
        ))}
      </ol>
      <dl className="grid grid-cols-2 gap-y-1 border-t pt-3 text-sm">
        <dt className="text-muted-foreground">{t('crm.fees.paidSoFar')}</dt>
        <dd className="tabular text-right font-semibold">{formatINR(plan.paid)}</dd>
        <dt className="text-muted-foreground">{t('crm.fees.balance')}</dt>
        <dd className="tabular text-right font-bold">{formatINR(plan.balance)}</dd>
      </dl>
      {canRemind || canCollect ? (
        <div className="flex flex-wrap gap-2">
          {canRemind && plan.balance > 0 ? (
            <Button variant="secondary" className="flex-1" onClick={sendReminder} loading={remind.isPending} disabled={!plan.whatsappOptIn}>
              <MessageCircle aria-hidden="true" />
              {t('crm.fees.sendReminder')}
            </Button>
          ) : null}
          {canCollect && plan.balance > 0 ? (
            <Button className="flex-1" onClick={() => setRecordOpen(true)}>
              {t('crm.fees.recordPayment')}
            </Button>
          ) : null}
        </div>
      ) : null}
      {canRemind && plan.balance > 0 && !plan.whatsappOptIn ? <p className="text-xs text-muted-foreground">{t('crm.fees.noConsent')}</p> : null}
      <RecordPaymentDialog open={recordOpen} onOpenChange={setRecordOpen} plan={plan} />
    </div>
  );
}

export interface FeePlanPanelProps {
  studentId: string;
  canCollect: boolean;
  canRemind: boolean;
  onClose: () => void;
}

/** One student's instalments, with the two things an accountant does next: remind the family or record a payment. */
export function FeePlanPanel({ studentId, canCollect, canRemind, onClose }: FeePlanPanelProps) {
  const { t } = useTranslation();
  const plan = useFeePlan(studentId);
  return (
    <Card className="space-y-3 p-4" aria-live="polite">
      <div className="flex justify-end">
        <Button variant="ghost" size="sm" onClick={onClose}>
          <X aria-hidden="true" />
          {t('crm.fees.closePlan')}
        </Button>
      </div>
      <QueryState query={plan} skeleton={<Skeleton className="h-72 w-full rounded-xl" />}>
        {(data) => <PlanBody plan={data} canCollect={canCollect} canRemind={canRemind} />}
      </QueryState>
    </Card>
  );
}
