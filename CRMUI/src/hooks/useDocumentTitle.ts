import { useEffect } from 'react';
import { APP_NAME } from '@/config/constants';

/** Sets the browser tab title. Screen readers announce it when the route changes. */
export function useDocumentTitle(title: string): void {
  useEffect(() => {
    document.title = title ? `${title} · ${APP_NAME}` : APP_NAME;
  }, [title]);
}
