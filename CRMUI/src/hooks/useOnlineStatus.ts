import { useEffect, useState } from 'react';

/** True while the browser believes it has a network. It is a hint: a weak signal can still be "online" and fail. */
export function useOnlineStatus(): boolean {
  const [online, setOnline] = useState<boolean>(() => window.navigator.onLine);

  useEffect(() => {
    const goOnline = (): void => setOnline(true);
    const goOffline = (): void => setOnline(false);
    window.addEventListener('online', goOnline);
    window.addEventListener('offline', goOffline);
    return () => {
      window.removeEventListener('online', goOnline);
      window.removeEventListener('offline', goOffline);
    };
  }, []);

  return online;
}
