import { Link, NavLink, Outlet } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Logo } from '@/components/common/Logo';
import { LanguageToggle } from '@/components/common/LanguageToggle';
import { ThemeToggle } from '@/components/common/ThemeToggle';
import { Button } from '@/components/ui/button';
import { APP_NAME, SUPPORT_EMAIL } from '@/config/constants';
import { useAuth } from '@/hooks/useAuth';
import { cn } from '@/lib/cn';
import { homePathFor } from '../guards';
import { paths } from '../paths';

function linkClass({ isActive }: { isActive: boolean }): string {
  return cn(
    'inline-flex min-h-11 items-center rounded-xl px-3 text-sm font-semibold hover:bg-muted',
    isActive ? 'text-primary-text underline decoration-2 underline-offset-8' : 'text-foreground',
  );
}

export function PublicLayout({ padded = false }: { padded?: boolean }) {
  const { t } = useTranslation();
  const { user, signOut } = useAuth();

  return (
    <div className="flex min-h-dvh flex-col">
      <a
        href="#main"
        className="sr-only focus:not-sr-only focus:fixed focus:left-3 focus:top-3 focus:z-50 focus:rounded-xl focus:bg-primary focus:px-4 focus:py-2 focus:text-primary-foreground"
      >
        {t('app.skipToContent')}
      </a>

      <header className="border-b bg-card">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center gap-x-3 gap-y-1 px-4 py-2">
          <Logo />
          <nav aria-label={t('nav.main')} className="order-last flex w-full items-center gap-1 sm:order-none sm:ml-4 sm:w-auto">
            <NavLink to={paths.seriesList} className={linkClass}>
              {t('nav.testSeries')}
            </NavLink>
            <NavLink to={paths.pricing} className={linkClass}>
              {t('nav.pricing')}
            </NavLink>
            {!user || user.role === 'student' || user.role === 'applicant' ? (
              <NavLink to={paths.teach} className={linkClass}>
                {t('nav.teach')}
              </NavLink>
            ) : null}
          </nav>
          <div className="ml-auto flex items-center gap-1">
            <LanguageToggle />
            <ThemeToggle />
            {user?.role === 'applicant' ? (
              <Button variant="secondary" onClick={signOut}>
                {t('common.signOut')}
              </Button>
            ) : (
              <Button asChild>
                <Link to={user ? homePathFor(user.role) : paths.login}>{user ? t('nav.openApp') : t('nav.logIn')}</Link>
              </Button>
            )}
          </div>
        </div>
      </header>

      <main id="main" className={padded ? 'mx-auto w-full max-w-5xl flex-1 px-4 py-6' : 'flex-1'}>
        <Outlet />
      </main>

      <footer className="border-t bg-card">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center justify-between gap-2 px-4 py-4 text-sm text-muted-foreground">
          <p>{APP_NAME}</p>
          <a href={`mailto:${SUPPORT_EMAIL}`} className="inline-flex min-h-11 items-center font-semibold text-primary-text underline-offset-4 hover:underline">
            {SUPPORT_EMAIL}
          </a>
        </div>
      </footer>
    </div>
  );
}
