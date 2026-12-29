import { useEffect, useState } from 'react';

/**
 * Whole seconds left until a deadline, by the server's clock.
 * `serverOffsetMs` is the server time minus the device time at the moment the page loaded. Adding it to the
 * device clock gives the server time, so a phone with a wrong clock still shows the right time left.
 */
export function remainingSeconds(deadlineMs: number, serverOffsetMs: number, nowMs: number = Date.now()): number {
  return Math.max(0, Math.ceil((deadlineMs - (nowMs + serverOffsetMs)) / 1000));
}

export function useSecondsLeft(deadlineAt: string, serverOffsetMs: number, intervalMs = 500): number {
  const deadline = Date.parse(deadlineAt);
  const [left, setLeft] = useState<number>(() => remainingSeconds(deadline, serverOffsetMs));

  useEffect(() => {
    const tick = (): void => setLeft(remainingSeconds(deadline, serverOffsetMs));
    tick();
    const id = window.setInterval(tick, intervalMs);
    return () => window.clearInterval(id);
  }, [deadline, serverOffsetMs, intervalMs]);

  return left;
}
