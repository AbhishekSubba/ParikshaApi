import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { Mail, ShieldCheck, UserX } from 'lucide-react';
import { isApiError, errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { SUPPORT_EMAIL } from '@/config/constants';
import { useAuth } from '@/hooks/useAuth';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { AccountChooser } from './AccountChooser';

export function LoginPage() {
  const { t } = useTranslation();
  const { signIn } = useAuth();
  useDocumentTitle(t('nav.logIn'));

  const [chooserOpen, setChooserOpen] = useState(false);
  const [pendingEmail, setPendingEmail] = useState<string | null>(null);
  /** The email we could not find. While it is set, the "not registered" card replaces the sign-in card. */
  const [unknownEmail, setUnknownEmail] = useState<string | null>(null);

  async function handleChoose(email: string): Promise<void> {
    setPendingEmail(email);
    try {
      const user = await signIn(email);
      toast.success(t('auth.signedInAs', { name: user.name }));
      // RedirectIfAuthed around this page now sends the person to their home page.
    } catch (error) {
      if (isApiError(error) && error.code === 'ACCOUNT_NOT_FOUND') {
        setUnknownEmail(email);
        setChooserOpen(false);
      } else {
        toast.error(errorMessage(error));
      }
    } finally {
      setPendingEmail(null);
    }
  }

  return (
    <div className="mx-auto grid max-w-5xl gap-6 px-4 py-8 md:grid-cols-[1fr_22rem] md:py-14">
      <section aria-labelledby="login-title" className="space-y-5">
        {unknownEmail ? (
          <Card className="space-y-4 p-5" role="alert">
            <span aria-hidden="true" className="flex size-12 items-center justify-center rounded-full bg-warning-soft text-warning-text">
              <UserX className="size-6" />
            </span>
            <div className="space-y-1">
              <h1 id="login-title" className="text-2xl font-bold">
                {t('auth.notFoundTitle')}
              </h1>
              <p className="text-sm text-muted-foreground">{t('auth.notFoundMessage')}</p>
              <p className="break-all text-sm font-semibold">{unknownEmail}</p>
            </div>
            <p className="text-sm text-muted-foreground">{t('auth.notFoundHelp')}</p>
            <div className="flex flex-wrap gap-2">
              <Button
                onClick={() => {
                  setUnknownEmail(null);
                  setChooserOpen(true);
                }}
              >
                {t('auth.tryAnother')}
              </Button>
              <Button variant="secondary" asChild>
                <a href={`mailto:${SUPPORT_EMAIL}?subject=${encodeURIComponent('Add my email to my profile')}`}>{t('auth.contactInstitute')}</a>
              </Button>
            </div>
          </Card>
        ) : (
          <>
            <div className="space-y-2">
              <h1 id="login-title" className="text-3xl font-bold leading-tight">
                {t('auth.title')}
              </h1>
              <p className="max-w-md text-base text-muted-foreground">{t('auth.subtitle')}</p>
            </div>

            <Button size="lg" className="w-full sm:w-auto" onClick={() => setChooserOpen(true)}>
              <Mail aria-hidden="true" />
              {t('auth.continueWithGoogle')}
            </Button>

            <p className="flex max-w-md items-start gap-2 text-sm text-muted-foreground">
              <ShieldCheck className="mt-0.5 size-4 shrink-0 text-success-text" aria-hidden="true" />
              {t('auth.privacy')}
            </p>
            <p className="max-w-md text-xs text-muted-foreground">{t('auth.terms')}</p>
          </>
        )}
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

      <AccountChooser open={chooserOpen} onOpenChange={setChooserOpen} pendingEmail={pendingEmail} onChoose={(email) => void handleChoose(email)} />
    </div>
  );
}
