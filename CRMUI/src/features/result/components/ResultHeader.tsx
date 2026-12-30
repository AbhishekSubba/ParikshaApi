import { ArrowLeft, Download, Share2 } from 'lucide-react';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { PageHeader } from '@/components/common/PageHeader';
import { Button } from '@/components/ui/button';
import { useExitPath } from '@/hooks/useExitPath';
import { formatDateTime } from '@/lib/format';
import { durationLabel } from '@/features/student/lib/labels';
import type { ResultReport } from '@/types';

export interface ResultHeaderProps {
  report: ResultReport;
  onPrint: () => void;
}

export function ResultHeader({ report, onPrint }: ResultHeaderProps) {
  const { t } = useTranslation();
  const exit = useExitPath();

  async function share(): Promise<void> {
    const url = window.location.href;
    const title = t('result.share.title', { test: report.testName });
    try {
      if (typeof navigator.share === 'function') {
        await navigator.share({ title, url });
        return;
      }
      await navigator.clipboard.writeText(url);
      toast.success(t('result.share.copied'));
    } catch (error) {
      // Closing the phone's share sheet is not a failure.
      if (error instanceof DOMException && error.name === 'AbortError') return;
      toast.error(t('result.share.failed'));
    }
  }

  return (
    <header className="space-y-3">
      <Link
        to={exit}
        className="inline-flex min-h-11 items-center gap-1.5 rounded-lg text-sm font-semibold text-primary-text hover:underline print:hidden"
      >
        <ArrowLeft className="size-4" aria-hidden="true" />
        {t('result.back', { series: report.seriesName })}
      </Link>
      <PageHeader
        title={t('result.title', { test: report.testName })}
        description={t('result.meta', {
          series: report.seriesLabel,
          when: formatDateTime(report.submittedAt),
          duration: durationLabel(t, report.durationMinutes),
        })}
        actions={
          <div className="flex flex-wrap gap-2 print:hidden">
            <Button variant="secondary" onClick={onPrint}>
              <Download aria-hidden="true" />
              {t('result.download')}
            </Button>
            <Button variant="secondary" onClick={() => void share()}>
              <Share2 aria-hidden="true" />
              {t('result.share.button')}
            </Button>
          </div>
        }
      />
    </header>
  );
}
