import { useEffect } from 'react';
import { attemptDraftKey } from '@/config/constants';
import { readJson, remove, writeJson } from '@/lib/storage';
import type { AttemptAnswer } from '@/types';

interface Draft {
  answers: AttemptAnswer[];
  tabSwitchCount: number;
  savedAt: number;
}

/** Answers kept on this device from an earlier visit, in case the server never got them. */
export function readDraft(attemptId: string): Draft | null {
  return readJson<Draft | null>(attemptDraftKey(attemptId), null);
}

export function clearDraft(attemptId: string): void {
  remove(attemptDraftKey(attemptId));
}

/**
 * Keeps a copy of every answer on the device after each change. If the network drops, or the tab is closed
 * by mistake, nothing is lost: the copy is merged back in when the student returns.
 */
export function useDraftBackup(attemptId: string, answers: AttemptAnswer[], tabSwitchCount: number, changeToken: number): void {
  useEffect(() => {
    if (changeToken === 0) return;
    writeJson(attemptDraftKey(attemptId), { answers, tabSwitchCount, savedAt: Date.now() } satisfies Draft);
  }, [attemptId, changeToken]);
}
