import { useCallback, useEffect, useState } from 'react';

export interface Fullscreen {
  /** False on browsers that cannot show a page full screen, such as iPhone Safari. The button is hidden there. */
  supported: boolean;
  active: boolean;
  toggle: () => Promise<void>;
}

export function useFullscreen(): Fullscreen {
  const [active, setActive] = useState<boolean>(() => document.fullscreenElement !== null);

  useEffect(() => {
    const onChange = (): void => setActive(document.fullscreenElement !== null);
    document.addEventListener('fullscreenchange', onChange);
    return () => document.removeEventListener('fullscreenchange', onChange);
  }, []);

  const toggle = useCallback(async (): Promise<void> => {
    try {
      if (document.fullscreenElement) await document.exitFullscreen();
      else await document.documentElement.requestFullscreen();
    } catch {
      // The browser said no, for example because the page is in a frame. The test works the same without it.
    }
  }, []);

  return { supported: document.fullscreenEnabled, active, toggle };
}
