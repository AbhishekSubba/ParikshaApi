import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { env } from '@/config/env';

interface GoogleId {
  initialize: (options: { client_id: string; callback: (response: { credential?: string }) => void }) => void;
  renderButton: (parent: HTMLElement, options: Record<string, string | number>) => void;
}

declare global {
  interface Window {
    google?: { accounts: { id: GoogleId } };
  }
}

const SCRIPT = 'https://accounts.google.com/gsi/client';
let loading: Promise<void> | null = null;

/** Google's own script, loaded only on the sign-in page and only once. A failed try can be repeated. */
function loadGoogle(): Promise<void> {
  if (window.google) return Promise.resolve();
  loading ??= new Promise<void>((resolve, reject) => {
    const script = document.createElement('script');
    script.src = SCRIPT;
    script.async = true;
    script.onload = () => resolve();
    script.onerror = () => {
      script.remove();
      loading = null;
      reject(new Error('Google sign-in could not be loaded.'));
    };
    document.head.appendChild(script);
  });
  return loading;
}

/** Google's sign-in button. It gives an ID token, which the server checks with Google. Our app never sees a password. */
export function GoogleButton({ onToken }: { onToken: (idToken: string) => void }) {
  const { t, i18n } = useTranslation();
  const holder = useRef<HTMLDivElement>(null);
  const latest = useRef(onToken);
  latest.current = onToken;
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    let active = true;
    loadGoogle()
      .then(() => {
        if (!active || !holder.current || !window.google) return;
        window.google.accounts.id.initialize({ client_id: env.googleClientId, callback: ({ credential }) => credential && latest.current(credential) });
        holder.current.replaceChildren();
        window.google.accounts.id.renderButton(holder.current, { theme: 'outline', size: 'large', shape: 'pill', text: 'continue_with', width: 280, locale: i18n.language });
      })
      .catch(() => active && setFailed(true));
    return () => {
      active = false;
    };
  }, [i18n.language]);

  if (failed) {
    return (
      <p role="alert" className="rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
        {t('auth.googleFailed')}
      </p>
    );
  }
  return <div ref={holder} className="min-h-11" />;
}
