import { AlertTriangle } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import type { SubmitReason } from '@/types';

export interface AutoSubmitNoticeProps {
  reason: SubmitReason;
  tabSwitchCount: number;
}

/** Said once, near the top, when the system and not the student ended the test. */
export function AutoSubmitNotice({ reason, tabSwitchCount }: AutoSubmitNoticeProps) {
  const { t } = useTranslation();
  if (reason === 'student') return null;

  return (
    <div role="note" className="flex items-start gap-3 rounded-xl border border-warning bg-warning-soft p-3 text-sm text-warning-text">
      <AlertTriangle className="mt-0.5 size-5 shrink-0" aria-hidden="true" />
      <div className="space-y-0.5">
        <p className="font-bold">{t(`result.autoSubmit.${reason === 'timeout' ? 'timeoutTitle' : 'tabLimitTitle'}`)}</p>
        <p>
          {reason === 'timeout'
            ? t('result.autoSubmit.timeoutText')
            : t('result.autoSubmit.tabLimitText', { count: tabSwitchCount })}
        </p>
      </div>
    </div>
  );
}
