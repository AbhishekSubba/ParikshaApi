import { useEffect, useRef } from 'react';

/** Away for less than this long is ignored, so a notification or a quick glance does not count. */
const MIN_AWAY_MS = 1500;

export interface TabSwitchGuardOptions {
  enabled: boolean;
  /** Called when the student comes back after leaving the page. Gets how long they were away. */
  onReturn: (awayMs: number) => void;
}

/**
 * Notices when the student leaves the test page (another tab, another app) and tells the page when they return.
 * Switching tabs fires both "hidden" and "blur", so only the first one starts the clock.
 */
export function useTabSwitchGuard({ enabled, onReturn }: TabSwitchGuardOptions): void {
  const leftAt = useRef<number | null>(null);
  const onReturnRef = useRef(onReturn);
  onReturnRef.current = onReturn;

  useEffect(() => {
    if (!enabled) return undefined;

    const left = (): void => {
      if (leftAt.current === null) leftAt.current = Date.now();
    };
    const back = (): void => {
      if (leftAt.current === null) return;
      const away = Date.now() - leftAt.current;
      leftAt.current = null;
      if (away >= MIN_AWAY_MS) onReturnRef.current(away);
    };
    const onVisibility = (): void => (document.hidden ? left() : back());

    document.addEventListener('visibilitychange', onVisibility);
    window.addEventListener('blur', left);
    window.addEventListener('focus', back);
    return () => {
      document.removeEventListener('visibilitychange', onVisibility);
      window.removeEventListener('blur', left);
      window.removeEventListener('focus', back);
    };
  }, [enabled]);
}
