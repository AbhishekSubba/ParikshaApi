import { useCallback, useEffect, useState } from 'react';
import { flushSync } from 'react-dom';

/**
 * The review keeps most solutions closed on screen. A printed copy should have all of them.
 * `printing` turns true just before the browser prints (from our button or from Ctrl+P) and false afterwards.
 * `print()` is for the button: it opens everything, waits for the screen to draw it, then opens the print dialog.
 */
export function usePrintMode(): { printing: boolean; print: () => void } {
  const [printing, setPrinting] = useState(false);

  useEffect(() => {
    const before = (): void => flushSync(() => setPrinting(true));
    const after = (): void => setPrinting(false);
    window.addEventListener('beforeprint', before);
    window.addEventListener('afterprint', after);
    return () => {
      window.removeEventListener('beforeprint', before);
      window.removeEventListener('afterprint', after);
    };
  }, []);

  const print = useCallback(() => {
    // window.print() fires "beforeprint" itself, so the state is set there. This only makes it explicit
    // for browsers that do not fire the event before the dialog opens.
    flushSync(() => setPrinting(true));
    window.print();
  }, []);

  return { printing, print };
}
