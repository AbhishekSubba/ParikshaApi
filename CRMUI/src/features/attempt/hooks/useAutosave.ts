import { useCallback, useEffect, useRef, useState } from 'react';
import { saveAnswers } from '@/api/attempt.api';
import { isApiError } from '@/api/errors';
import type { AttemptAnswer, Id } from '@/types';

export type SaveStatus = 'saved' | 'saving' | 'offline' | 'error';

/** After a change, wait this long for more changes before saving, so typing a number is one save and not five. */
const SAVE_DELAY_MS = 1200;
const FIRST_RETRY_MS = 2000;
const LAST_RETRY_MS = 30_000;

export interface Pending {
  answers: AttemptAnswer[];
  versions: Record<Id, number>;
  tabSwitchCount: number;
}

export interface AutosaveOptions {
  attemptId: string;
  /** Reads the newest answers that the server does not have yet. Called fresh every time, so it never uses old data. */
  read: () => Pending;
  /** Goes up whenever something changes, which starts a save. */
  changeToken: number;
  /** Called with the versions that were saved, so the reducer can mark them as clean. */
  onSaved: (versions: Record<Id, number>) => void;
  /** How many tab-switch warnings the server already knows about. */
  savedTabSwitchCount: number;
  /** Turn saving off once the test is being submitted. */
  enabled: boolean;
}

export interface Autosave {
  status: SaveStatus;
  /** When the server last confirmed a save, as an ISO time. Empty until the first save. */
  lastSavedAt: string | null;
  /** Saves everything now. Returns true when the server has every answer. */
  flush: () => Promise<boolean>;
}

function looksOffline(error: unknown): boolean {
  return !window.navigator.onLine || error instanceof TypeError;
}

/**
 * Keeps the server in step with the answers, without the student doing anything.
 *
 * Saves are one at a time. If the network is gone, the answers stay safe on the device (see useDraftBackup),
 * and saving is tried again with growing pauses and as soon as the browser says it is back online.
 */
export function useAutosave({ attemptId, read, changeToken, onSaved, savedTabSwitchCount, enabled }: AutosaveOptions): Autosave {
  const [status, setStatus] = useState<SaveStatus>('saved');
  const [lastSavedAt, setLastSavedAt] = useState<string | null>(null);

  const readRef = useRef(read);
  const onSavedRef = useRef(onSaved);
  const enabledRef = useRef(enabled);
  readRef.current = read;
  onSavedRef.current = onSaved;
  enabledRef.current = enabled;

  const sentTabSwitches = useRef(savedTabSwitchCount);
  const timer = useRef<number | undefined>(undefined);
  const retryDelay = useRef(FIRST_RETRY_MS);
  const chain = useRef<Promise<boolean>>(Promise.resolve(true));
  const stopped = useRef(false);

  const hasPending = useCallback((): boolean => {
    const pending = readRef.current();
    return pending.answers.length > 0 || pending.tabSwitchCount > sentTabSwitches.current;
  }, []);

  const saveOnce = useCallback(async (): Promise<boolean> => {
    const pending = readRef.current();
    setStatus('saving');
    try {
      const response = await saveAnswers(attemptId, { answers: pending.answers, tabSwitchCount: pending.tabSwitchCount });
      sentTabSwitches.current = Math.max(sentTabSwitches.current, pending.tabSwitchCount);
      onSavedRef.current(pending.versions);
      setLastSavedAt(response.savedAt);
      setStatus('saved');
      retryDelay.current = FIRST_RETRY_MS;
      return true;
    } catch (error) {
      if (isApiError(error) && error.status === 409) {
        // The test has ended on the server. Retrying cannot help. The timer submits the test.
        stopped.current = true;
        setStatus('error');
        return false;
      }
      setStatus(looksOffline(error) ? 'offline' : 'error');
      return false;
    }
  }, [attemptId]);

  const scheduleRetry = useCallback((run: () => Promise<boolean>): void => {
    if (stopped.current) return;
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => {
      void run().then((saved) => {
        if (!saved) scheduleRetry(run);
      });
    }, retryDelay.current);
    retryDelay.current = Math.min(LAST_RETRY_MS, retryDelay.current * 2);
  }, []);

  /** Saves until nothing is left to save, one request at a time. */
  const run = useCallback((): Promise<boolean> => {
    chain.current = chain.current.then(async () => {
      while (enabledRef.current && hasPending()) {
        if (!(await saveOnce())) return false;
      }
      return true;
    });
    return chain.current;
  }, [hasPending, saveOnce]);

  const flush = useCallback((): Promise<boolean> => {
    window.clearTimeout(timer.current);
    stopped.current = false;
    return run();
  }, [run]);

  // Something changed: save soon.
  useEffect(() => {
    if (!enabled || changeToken === 0) return undefined;
    window.clearTimeout(timer.current);
    timer.current = window.setTimeout(() => {
      void run().then((saved) => {
        if (!saved) scheduleRetry(run);
      });
    }, SAVE_DELAY_MS);
    return () => window.clearTimeout(timer.current);
  }, [changeToken, enabled, run, scheduleRetry]);

  // The phone found a network again: save now. It lost the network: say so right away.
  useEffect(() => {
    const goneOnline = (): void => {
      stopped.current = false;
      retryDelay.current = FIRST_RETRY_MS;
      window.clearTimeout(timer.current);
      void run().then((saved) => {
        if (!saved) scheduleRetry(run);
      });
    };
    const goneOffline = (): void => setStatus('offline');
    window.addEventListener('online', goneOnline);
    window.addEventListener('offline', goneOffline);
    return () => {
      window.removeEventListener('online', goneOnline);
      window.removeEventListener('offline', goneOffline);
    };
  }, [run, scheduleRetry]);

  return { status, lastSavedAt, flush };
}
