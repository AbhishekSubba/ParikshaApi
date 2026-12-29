import { useEffect, useState } from 'react';

/**
 * Tells which section of a long page is being read, so the in-page menu can mark it.
 * A section counts as current once its top passes the line just under the sticky bars.
 */
export function useScrollSpy(ids: readonly string[], offsetPx = 140): string {
  const [active, setActive] = useState<string>(ids[0] ?? '');
  const joined = ids.join('|');

  useEffect(() => {
    const list = joined.split('|').filter(Boolean);
    if (list.length === 0 || typeof IntersectionObserver === 'undefined') return undefined;

    const visible = new Set<string>();
    const observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) visible.add(entry.target.id);
          else visible.delete(entry.target.id);
        }
        // Of the sections on screen, the first one in page order is the one being read.
        const current = list.find((id) => visible.has(id));
        if (current) setActive(current);
      },
      // A thin band just under the sticky bars: only the section crossing it is reported.
      { rootMargin: `-${offsetPx}px 0px -60% 0px`, threshold: 0 },
    );

    for (const id of list) {
      const element = document.getElementById(id);
      if (element) observer.observe(element);
    }
    return () => observer.disconnect();
  }, [joined, offsetPx]);

  return active;
}
