import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { Mail, ShieldCheck } from 'lucide-react';
import type { SignInWith } from '@/api/auth.api';
import { errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { env } from '@/config/env';
import { useAuth } from '@/hooks/useAuth';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { AccountChooser } from './AccountChooser';
import { GoogleButton } from './GoogleButton';

export function LoginPage() {
  const { t } = useTranslation();
  const { signIn } = useAuth();
  useDocumentTitle(t('nav.logIn'));

  const [chooserOpen, setChooserOpen] = useState(false);
  const [pendingEmail, setPendingEmail] = useState<string | null>(null);

  async function handleSignIn(identity: SignInWith): Promise<void> {
    setPendingEmail('email' in identity ? identity.email : null);
    try {
      const user = await signIn(identity);
      toast.success(t('auth.signedInAs', { name: user.name }));
      // RedirectIfAuthed around this page now sends the person to their home page.
    } catch (error) {
      toast.error(errorMessage(error));
    } finally {
      setPendingEmail(null);
    }
  }

  // The chooser signs in with an email alone, so it exists only in the demo build and while the API runs on a developer's own computer.
  const hasChooser = env.useMockApi || env.devLogin;
  const hasGoogle = !env.useMockApi && env.googleClientId.length > 0;

  return (
    <div className="mx-auto grid max-w-5xl gap-6 px-4 py-8 md:grid-cols-[1fr_22rem] md:py-14">
      <section aria-labelledby="login-title" className="space-y-5">
        <div className="space-y-2">
          <h1 id="login-title" className="text-3xl font-bold leading-tight">
            {t('auth.title')}
          </h1>
          <p className="max-w-md text-base text-muted-foreground">{t('auth.subtitle')}</p>
        </div>

        {hasGoogle ? <GoogleButton onToken={(idToken) => void handleSignIn({ idToken })} /> : null}
        {hasChooser ? (
          <Button size="lg" variant={hasGoogle ? 'secondary' : 'primary'} className="w-full sm:w-auto" onClick={() => setChooserOpen(true)}>
            <Mail aria-hidden="true" />
            {t(hasGoogle ? 'auth.testAccount' : 'auth.continueWithGoogle')}
          </Button>
        ) : null}
        {!hasGoogle && !hasChooser ? (
          <p role="alert" className="max-w-md rounded-xl bg-warning-soft p-3 text-sm font-semibold text-warning-text">
            {t('auth.notConfigured')}
          </p>
        ) : null}

        <p className="flex max-w-md items-start gap-2 text-sm text-muted-foreground">
          <ShieldCheck className="mt-0.5 size-4 shrink-0 text-success-text" aria-hidden="true" />
          {t('auth.privacy')}
        </p>
        <p className="max-w-md text-xs text-muted-foreground">{t('auth.terms')}</p>
      </section>

      <aside aria-labelledby="next-title">
        <Card className="p-5">
          <h2 id="next-title" className="text-base font-bold">
            {t('auth.whatHappensNext')}
          </h2>
          <ol className="mt-3 space-y-3">
            {(['auth.step1', 'auth.step2', 'auth.step3'] as const).map((key, index) => (
              <li key={key} className="flex items-start gap-3 text-sm">
                <span
                  aria-hidden="true"
                  className="flex size-6 shrink-0 items-center justify-center rounded-full bg-primary-soft text-xs font-bold text-primary-text"
                >
                  {index + 1}
                </span>
                <span className="pt-0.5">{t(key)}</span>
              </li>
            ))}
          </ol>
        </Card>
      </aside>

      {hasChooser ? <AccountChooser open={chooserOpen} onOpenChange={setChooserOpen} pendingEmail={pendingEmail} onChoose={(email) => void handleSignIn({ email })} /> : null}
    </div>
  );
}
