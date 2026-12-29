import { useEffect, useRef, useState } from 'react';
import { Timer } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { useSecondsLeft } from '@/hooks/useSecondsLeft';
import { cn } from '@/lib/cn';
import { formatClock, formatDuration } from '@/lib/format';

/** The times, in seconds left, at which the timer tells a screen reader how long is left. */
const ANNOUNCE_AT: readonly number[] = [600, 300, 60];

export interface ExamTimerProps {
  /** When the test ends, by the server's clock. */
  deadlineAt: string;
  /** Server time minus device time, in milliseconds. */
  serverOffsetMs: number;
  /** Called once when the time reaches zero. */
  onExpire: () => void;
  className?: string;
}

/**
 * The countdown. It looks at the server's deadline, not at a number that counts down by itself,
 * so closing the tab or a slow phone cannot give the student extra time.
 *
 * Colour changes in the last five minutes always come with the clock icon and the words in the label,
 * so it is never colour alone. A screen reader hears the time left at 10, 5 and 1 minutes, not every second.
 */
export function ExamTimer({ deadlineAt, serverOffsetMs, onExpire, className }: ExamTimerProps) {
  const { t } = useTranslation();
  const left = useSecondsLeft(deadlineAt, serverOffsetMs);
  const [announcement, setAnnouncement] = useState('');

  const expired = useRef(false);
  const onExpireRef = useRef(onExpire);
  onExpireRef.current = onExpire;
  const previous = useRef(left);

  useEffect(() => {
    if (left === 0 && !expired.current) {
      expired.current = true;
      onExpireRef.current();
    }
    const crossed = ANNOUNCE_AT.find((mark) => previous.current > mark && left <= mark);
    if (crossed !== undefined) setAnnouncement(t('exam.timer.minutesLeft', { count: crossed / 60 }));
    previous.current = left;
  }, [left, t]);

  const tone = left <= 60 ? 'text-destructive-text' : left <= 300 ? 'text-warning-text' : 'text-foreground';
  // Whole minutes only, so the label does not change every second.
  const spoken = formatDuration(Math.floor(left / 60) * 60);

  return (
    <div
      role="timer"
      aria-label={t('exam.timer.aria', { time: spoken })}
      className={cn('flex items-center gap-1.5 rounded-xl border bg-muted px-2.5 py-1.5', tone, className)}
    >
      <Timer className="size-[18px] shrink-0" aria-hidden="true" />
      <span aria-hidden="true" className="tabular text-base font-bold">
        {formatClock(left)}
      </span>
      <span role="status" className="sr-only">
        {announcement}
      </span>
    </div>
  );
}
