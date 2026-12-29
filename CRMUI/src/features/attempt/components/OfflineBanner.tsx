import { WifiOff } from 'lucide-react';
import { useTranslation } from 'react-i18next';

/** Shown while the phone has no network. Tells the student their answers are safe and that nothing is needed from them. */
export function OfflineBanner() {
  const { t } = useTranslation();
  return (
    <div role="alert" className="flex shrink-0 items-start gap-2.5 border-b border-warning bg-warning-soft px-3 py-2.5 text-[13px] leading-[18px] text-warning-text">
      <WifiOff className="size-5 shrink-0" aria-hidden="true" />
      <p>
        <strong>{t('exam.attempt.offlineTitle')}</strong> {t('exam.attempt.offlineText')}
      </p>
    </div>
  );
}
