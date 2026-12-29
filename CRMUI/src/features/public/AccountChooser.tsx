import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { ChevronRight, Plus } from 'lucide-react';
import { Avatar } from '@/components/ui/avatar';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { env } from '@/config/env';
import { devAccounts } from '@/config/devAccounts';
import { demoAccounts } from '@/mocks/users';
import { googleEmailSchema, type GoogleEmailForm } from '@/schemas/auth.schema';

export interface AccountChooserProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** The email that is being signed in right now, or null. Shows a spinner on that row. */
  pendingEmail: string | null;
  onChoose: (email: string) => void;
}

/**
 * Stands in for Google's own account picker. The real build opens Google Identity Services instead.
 * It carries no Google branding, because this is not Google's screen.
 */
export function AccountChooser({ open, onOpenChange, pendingEmail, onChoose }: AccountChooserProps) {
  const { t } = useTranslation();
  // Mock build: the mock people. Real API with the development login: the people the API creates on its first start.
  const accounts = env.useMockApi ? demoAccounts : devAccounts;
  const [showForm, setShowForm] = useState(false);
  const busy = pendingEmail !== null;

  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<GoogleEmailForm>({ resolver: zodResolver(googleEmailSchema), defaultValues: { email: '' } });

  return (
    <Dialog open={open} onOpenChange={(next) => (busy ? undefined : onOpenChange(next))}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{t('auth.chooserTitle')}</DialogTitle>
          <DialogDescription>{t('auth.chooserHint')}</DialogDescription>
        </DialogHeader>

        <ul className="space-y-2">
          {accounts.map((account) => (
            <li key={account.id}>
              <button
                type="button"
                disabled={busy}
                onClick={() => onChoose(account.email)}
                aria-busy={pendingEmail === account.email || undefined}
                className="flex min-h-14 w-full items-center gap-3 rounded-xl border bg-card px-3 py-2 text-left hover:bg-muted disabled:cursor-not-allowed disabled:opacity-60"
              >
                <Avatar name={account.name} />
                <span className="min-w-0 flex-1">
                  <span className="block truncate text-sm font-semibold">{account.name}</span>
                  <span className="block truncate text-xs text-muted-foreground">{account.email}</span>
                  {account.roleLabel ? <span className="block text-xs font-semibold text-primary-text">{account.roleLabel}</span> : null}
                </span>
                <ChevronRight className="size-4 text-muted-foreground" aria-hidden="true" />
              </button>
            </li>
          ))}
        </ul>

        {showForm ? (
          <form
            noValidate
            onSubmit={(event) => void handleSubmit((values) => onChoose(values.email))(event)}
            className="space-y-2 rounded-xl border bg-muted p-3"
          >
            <Label htmlFor="chooser-email">{t('auth.emailLabel')}</Label>
            <Input
              id="chooser-email"
              type="email"
              inputMode="email"
              autoComplete="email"
              placeholder="name@gmail.com"
              invalid={Boolean(errors.email)}
              aria-describedby={errors.email ? 'chooser-email-error' : undefined}
              disabled={busy}
              {...register('email')}
            />
            {errors.email ? (
              <p id="chooser-email-error" role="alert" className="text-sm font-semibold text-destructive-text">
                {errors.email.message}
              </p>
            ) : null}
            <Button type="submit" className="w-full" loading={busy && !accounts.some((a) => a.email === pendingEmail)}>
              {t('auth.signIn')}
            </Button>
          </form>
        ) : (
          <Button variant="secondary" className="w-full" onClick={() => setShowForm(true)} disabled={busy}>
            <Plus aria-hidden="true" />
            {t('auth.useAnother')}
          </Button>
        )}
      </DialogContent>
    </Dialog>
  );
}
