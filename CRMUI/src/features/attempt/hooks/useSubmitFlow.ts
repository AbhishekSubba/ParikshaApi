import { useCallback, useEffect, useRef, useState } from 'react';
import { submitAttempt } from '@/api/attempt.api';
import { errorMessage, isApiError } from '@/api/errors';
import type { AttemptAnswer, SubmitReason } from '@/types';
import type { SubmitPhase } from '../components/SubmitDialog';

/** Reasons that the student did not choose. They show the "time is up" dialog, which cannot be closed. */
export type ForcedReason = Exclude<SubmitReason, 'student'>;

export interface SubmitFlowOptions {
  attemptId: string;
  /** Saves what is waiting. Resolves false when the server could not be reached. */
  flush: () => Promise<boolean>;
  /** Reads every answer at the moment of sending, so nothing is left out. */
  build: () => { answers: AttemptAnswer[]; tabSwitchCount: number };
  /** The server has the test. Leave the screen. */
  onDone: () => void;
}

export interface SubmitFlow {
  phase: SubmitPhase;
  error: string | undefined;
  /** Set once the timer or the warning limit has started the submit. */
  forced: ForcedReason | null;
  submit: (reason: SubmitReason) => Promise<void>;
  /** Back to the question, for a student who changed their mind after a failed try. */
  reset: () => void;
}

const RETRY_MS = 4000;

function isNetworkError(error: unknown): boolean {
  return error instanceof TypeError || !window.navigator.onLine;
}

/** Resolves when the browser says the network is back, or after a short wait, whichever comes first. */
function waitForNetwork(): Promise<void> {
  return new Promise((resolve) => {
    const finish = (): void => {
      window.clearTimeout(timer);
      window.removeEventListener('online', finish);
      resolve();
    };
    const timer = window.setTimeout(finish, RETRY_MS);
    window.addEventListener('online', finish);
  });
}

/**
 * Sends the test. If there is no network it waits and tries again by itself, because ending a test must never
 * be lost to a weak signal. Only one submit runs at a time, so a tap, a timer and a warning limit cannot overlap.
 */
export function useSubmitFlow({ attemptId, flush, build, onDone }: SubmitFlowOptions): SubmitFlow {
  const [phase, setPhase] = useState<SubmitPhase>('confirm');
  const [error, setError] = useState<string | undefined>(undefined);
  const [forced, setForced] = useState<ForcedReason | null>(null);

  const running = useRef(false);
  const mounted = useRef(true);
  const flushRef = useRef(flush);
  const buildRef = useRef(build);
  const onDoneRef = useRef(onDone);
  flushRef.current = flush;
  buildRef.current = build;
  onDoneRef.current = onDone;

  useEffect(() => {
    mounted.current = true;
    return () => {
      mounted.current = false;
    };
  }, []);

  const submit = useCallback(
    async (reason: SubmitReason): Promise<void> => {
      if (running.current) return;
      running.current = true;
      if (reason !== 'student') setForced(reason);
      setError(undefined);
      setPhase('submitting');

      try {
        for (;;) {
          try {
            await flushRef.current();
            const { answers, tabSwitchCount } = buildRef.current();
            await submitAttempt(attemptId, { answers, tabSwitchCount, reason });
            if (mounted.current) onDoneRef.current();
            return;
          } catch (caught) {
            // The server already has the test (sent twice, or ended by its own clock). That is the outcome we want.
            if (isApiError(caught) && caught.code === 'ATTEMPT_SUBMITTED') {
              if (mounted.current) onDoneRef.current();
              return;
            }
            if (isApiError(caught) || !isNetworkError(caught)) throw caught;
            if (!mounted.current) return;
            setPhase('waiting');
            await waitForNetwork();
            if (!mounted.current) return;
            setPhase('submitting');
          }
        }
      } catch (caught) {
        running.current = false;
        if (mounted.current) {
          setError(errorMessage(caught));
          setPhase('failed');
        }
      }
    },
    [attemptId],
  );

  const reset = useCallback((): void => {
    if (running.current) return;
    setPhase('confirm');
    setError(undefined);
  }, []);

  return { phase, error, forced, submit, reset };
}
