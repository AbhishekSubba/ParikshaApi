import { STORAGE_KEYS } from '@/config/constants';
import { readString } from '@/lib/storage';
import { ApiError } from './errors';

export interface SimulateOptions {
  minMs?: number;
  maxMs?: number;
}

/**
 * Runs a function after a short delay, like a real network call would.
 * To see the error states, run this in the browser console and reload:
 *   localStorage.setItem('exams.mock.fail', '1')
 */
export function simulate<T>(produce: () => T, options: SimulateOptions = {}): Promise<T> {
  const { minMs = 250, maxMs = 600 } = options;
  const wait = minMs + Math.random() * (maxMs - minMs);

  return new Promise<T>((resolve, reject) => {
    window.setTimeout(() => {
      if (readString(STORAGE_KEYS.mockFail) === '1') {
        reject(new ApiError(503, { code: 'SERVICE_UNAVAILABLE', message: 'The server did not respond. Try again in a moment.' }));
        return;
      }
      try {
        resolve(produce());
      } catch (error) {
        reject(error);
      }
    }, wait);
  });
}
