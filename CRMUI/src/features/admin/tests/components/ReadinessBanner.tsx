import { useTranslation } from 'react-i18next';
import { AlertTriangle, CheckCircle2, Lock } from 'lucide-react';
import { formatDateTime } from '@/lib/format';
import type { ScheduleBlocker } from '@/lib/testRules';
import type { IsoDateTime, TestStatus } from '@/types';
import { blockerMessage } from '../lib/blockerText';

export interface ReadinessBannerProps {
  status: TestStatus;
  blockers: ScheduleBlocker[];
  opensAt: IsoDateTime | null;
  /** Messages the server gave when it refused to schedule. They are shown instead of our own while they apply. */
  serverProblems: string[];
}

/** One strip that says whether the test can be scheduled yet, and if not, the first thing to do. */
export function ReadinessBanner({ status, blockers, opensAt, serverProblems }: ReadinessBannerProps) {
  const { t } = useTranslation();

  if (status === 'live' || status === 'ended') {
    return (
      <p role="status" className="flex items-start gap-2 rounded-xl bg-muted p-3 text-sm font-semibold">
        <Lock className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
        {t(status === 'live' ? 'admin.tests.lockedLive' : 'admin.tests.lockedEnded')}
      </p>
    );
  }

  if (serverProblems.length > 0) {
    return (
      <div role="alert" className="flex items-start gap-2 rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
        <AlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
        <ul className="space-y-0.5">
          {serverProblems.map((problem) => (
            <li key={problem}>{problem}</li>
          ))}
        </ul>
      </div>
    );
  }

  if (blockers.length === 0) {
    return (
      <p role="status" className="flex items-start gap-2 rounded-xl bg-success-soft p-3 text-sm font-semibold text-success-text">
        <CheckCircle2 className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
        {status === 'scheduled' && opensAt ? t('admin.tests.scheduledFor', { when: formatDateTime(opensAt) }) : t('admin.tests.ready')}
      </p>
    );
  }

  return (
    <div role="status" className="flex items-start gap-2 rounded-xl bg-warning-soft p-3 text-sm font-semibold text-warning-text">
      <AlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
      <ul className="space-y-0.5">
        {blockers.map((blocker) => {
          const message = blockerMessage(blocker);
          return <li key={`${blocker.code}-${'sectionName' in blocker ? blocker.sectionName : ''}`}>{t(message.key, message.values)}</li>;
        })}
      </ul>
    </div>
  );
}
