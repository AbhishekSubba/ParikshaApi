import { useEffect, useRef } from 'react';
import { useBlocker } from 'react-router-dom';

export interface UnsavedChangesGuard {
  /** True while the person tried to leave and has not answered yet. */
  isBlocked: boolean;
  /** Let the person go where they were heading. */
  proceed: () => void;
  /** Keep the person on the screen. */
  stay: () => void;
  /** Call right before leaving on purpose, for example after saving, so the guard does not ask. */
  allowNextNavigation: () => void;
}

/**
 * Stops the person from losing what they typed. Moving to another screen asks first, and so does closing the tab or reloading.
 */
export function useUnsavedChangesGuard(hasChanges: boolean): UnsavedChangesGuard {
  const allowed = useRef(false);
  const proceeding = useRef(false);
  const blocker = useBlocker(({ currentLocation, nextLocation }) => !allowed.current && hasChanges && currentLocation.pathname !== nextLocation.pathname);

  useEffect(() => {
    if (!hasChanges) return undefined;
    const warn = (event: BeforeUnloadEvent): void => {
      if (allowed.current) return;
      event.preventDefault();
    };
    window.addEventListener('beforeunload', warn);
    return () => window.removeEventListener('beforeunload', warn);
  }, [hasChanges]);

  return {
    isBlocked: blocker.state === 'blocked',
    proceed: () => {
      proceeding.current = true;
      blocker.proceed?.();
    },
    // A dialog that closes after "Leave" also reports that it closed. That must not cancel the move.
    stay: () => {
      if (!proceeding.current) blocker.reset?.();
    },
    allowNextNavigation: () => {
      allowed.current = true;
    },
  };
}
