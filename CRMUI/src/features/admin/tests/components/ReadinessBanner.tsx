import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { AlertTriangle, CheckCircle2, Eye, Lock, MessageSquareWarning } from 'lucide-react';
import { cn } from '@/lib/cn';
import { formatDateTime } from '@/lib/format';
import type { TestBlocker } from '@/lib/testRules';
import type { IsoDateTime, ReviewStatus, TestStatus } from '@/types';
import { blockerMessage } from '../lib/blockerText';

export interface ReadinessBannerProps {
  status: TestStatus;
  review: ReviewStatus;
  reviewNote: string | undefined;
  reviewedBy: string;
  blockers: TestBlocker[];
  opensAt: IsoDateTime | null;
  closesAt: IsoDateTime | undefined;
  canEdit: boolean;
  /** Messages the server gave when it refused a step. They are shown instead of our own while they apply. */
  serverProblems: string[];
}

const tones = {
  neutral: 'bg-muted',
  success: 'bg-success-soft text-success-text',
  warning: 'bg-warning-soft text-warning-text',
  danger: 'bg-destructive-soft text-destructive-text',
} as const;

function Strip({ tone, icon, alert = false, children }: { tone: keyof typeof tones; icon: ReactNode; alert?: boolean; children: ReactNode }) {
  return (
    <div role={alert ? 'alert' : 'status'} className={cn('flex items-start gap-2 rounded-xl p-3 text-sm font-semibold [&_svg]:mt-0.5 [&_svg]:size-4 [&_svg]:shrink-0', tones[tone])}>
      {icon}
      <div className="min-w-0 space-y-0.5">{children}</div>
    </div>
  );
}

/** Where the test stands on its way from draft to live, and the next thing to do. */
export function ReadinessBanner({ status, review, reviewNote, reviewedBy, blockers, opensAt, closesAt, canEdit, serverProblems }: ReadinessBannerProps) {
  const { t } = useTranslation();

  if (status === 'live' || status === 'ended') {
    return (
      <Strip tone="neutral" icon={<Lock aria-hidden="true" />}>
        <p>{t(status === 'live' ? 'admin.tests.lockedLive' : 'admin.tests.lockedEnded')}</p>
        {status === 'live' ? <p className="font-normal">{closesAt ? t('admin.tests.closesOn', { when: formatDateTime(closesAt) }) : t('admin.tests.staysOpen')}</p> : null}
      </Strip>
    );
  }

  return (
    <div className="space-y-2">
      {canEdit ? null : (
        <Strip tone="neutral" icon={<Lock aria-hidden="true" />}>
          <p>{t('admin.tests.notYours')}</p>
        </Strip>
      )}
      {serverProblems.length > 0 ? (
        <Strip tone="danger" alert icon={<AlertTriangle aria-hidden="true" />}>
          {serverProblems.map((problem) => (
            <p key={problem}>{problem}</p>
          ))}
        </Strip>
      ) : null}
      {review === 'changes-requested' ? (
        <Strip tone="warning" icon={<MessageSquareWarning aria-hidden="true" />}>
          <p>{t('admin.tests.review.changesBy', { name: reviewedBy })}</p>
          {reviewNote ? <p className="whitespace-pre-line font-normal">{reviewNote}</p> : null}
        </Strip>
      ) : null}
      {blockers.length > 0 ? (
        <Strip tone="warning" icon={<AlertTriangle aria-hidden="true" />}>
          {blockers.map((blocker) => {
            const message = blockerMessage(blocker);
            return <p key={`${blocker.code}-${'sectionName' in blocker ? blocker.sectionName : ''}`}>{t(message.key, message.values)}</p>;
          })}
        </Strip>
      ) : status === 'scheduled' && opensAt ? (
        <Strip tone="success" icon={<CheckCircle2 aria-hidden="true" />}>
          <p>{t('admin.tests.scheduledFor', { when: formatDateTime(opensAt) })}</p>
        </Strip>
      ) : review === 'submitted' ? (
        <Strip tone="warning" icon={<Eye aria-hidden="true" />}>
          <p>{t('admin.tests.review.waiting')}</p>
        </Strip>
      ) : review === 'approved' ? (
        <Strip tone="success" icon={<CheckCircle2 aria-hidden="true" />}>
          <p>{t('admin.tests.review.approvedBy', { name: reviewedBy })}</p>
        </Strip>
      ) : (
        <Strip tone="success" icon={<CheckCircle2 aria-hidden="true" />}>
          <p>{t('admin.tests.ready')}</p>
        </Strip>
      )}
    </div>
  );
}
