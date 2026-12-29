import type { FieldValues, Path, UseFormSetError } from 'react-hook-form';
import { isApiError } from '@/api/errors';

/**
 * Puts the server's complaints next to the fields they are about. Only the fields listed are looked at.
 * Returns true when at least one field got a message, so the caller knows whether anything is left to show on its own.
 */
export function applyServerErrors<T extends FieldValues>(error: unknown, setError: UseFormSetError<T>, fields: readonly Path<T>[]): boolean {
  if (!isApiError(error) || !error.details) return false;
  let any = false;
  for (const field of fields) {
    const message = error.details[field]?.[0];
    if (message) {
      setError(field, { type: 'server', message });
      any = true;
    }
  }
  return any;
}
