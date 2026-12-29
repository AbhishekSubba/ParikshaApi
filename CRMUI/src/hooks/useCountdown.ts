import { useEffect, useState } from 'react';

/** Milliseconds left until the target time. Refreshes every 30 seconds and stops at zero. */
export function useCountdown(targetIso: string): number {
  const target = new Date(targetIso).getTime();
  const [remaining, setRemaining] = useState<number>(() => Math.max(0, target - Date.now()));

  useEffect(() => {
    const tick = (): void => setRemaining(Math.max(0, target - Date.now()));
    tick();
    const id = window.setInterval(tick, 30_000);
    return () => window.clearInterval(id);
  }, [target]);

  return remaining;
}
