import { Maximize2, Minimize2 } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { ExamTimer } from '@/components/exam/ExamTimer';
import { Button } from '@/components/ui/button';
import { APP_NAME } from '@/config/constants';
import type { Fullscreen } from '../hooks/useFullscreen';

export interface AttemptHeaderProps {
  seriesLabel: string;
  testName: string;
  deadlineAt: string;
  serverOffsetMs: number;
  onExpire: () => void;
  fullscreen: Fullscreen;
}

/** The top bar during a test: where you are, the clock, and full screen. It has no menu, so nobody leaves by accident. */
export function AttemptHeader({ seriesLabel, testName, deadlineAt, serverOffsetMs, onExpire, fullscreen }: AttemptHeaderProps) {
  const { t } = useTranslation();

  return (
    <header className="flex h-14 shrink-0 items-center gap-2 border-b bg-card pl-3 pr-2">
      <span aria-hidden="true" className="flex size-7 shrink-0 items-center justify-center rounded-lg bg-primary text-sm font-bold text-primary-foreground">
        {APP_NAME.charAt(0)}
      </span>
      <div className="min-w-0 flex-1">
        <h1 className="truncate text-sm font-semibold">{seriesLabel}</h1>
        <p className="truncate text-[11px] text-muted-foreground">{testName}</p>
      </div>
      <ExamTimer deadlineAt={deadlineAt} serverOffsetMs={serverOffsetMs} onExpire={onExpire} />
      {fullscreen.supported ? (
        <Button
          variant="ghost"
          size="icon"
          onClick={() => void fullscreen.toggle()}
          aria-label={fullscreen.active ? t('exam.attempt.exitFullscreen') : t('exam.attempt.enterFullscreen')}
        >
          {fullscreen.active ? <Minimize2 className="size-5" aria-hidden="true" /> : <Maximize2 className="size-5" aria-hidden="true" />}
        </Button>
      ) : null}
    </header>
  );
}
