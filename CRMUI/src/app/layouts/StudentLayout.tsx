import { NavLink, Outlet } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { LanguageToggle } from '@/components/common/LanguageToggle';
import { Logo } from '@/components/common/Logo';
import { ThemeToggle } from '@/components/common/ThemeToggle';
import { cn } from '@/lib/cn';
import { studentNav } from '../nav';
import { paths } from '../paths';
import { UserMenu } from './UserMenu';

/**
 * The student app shell. Phone first: a slim top bar and five tabs fixed to the bottom.
 * From 768px up the tabs move into the top bar.
 */
export function StudentLayout() {
  const { t } = useTranslation();

  return (
    <div className="min-h-dvh pb-20 md:pb-0">
      <a
        href="#main"
        className="sr-only focus:not-sr-only focus:fixed focus:left-3 focus:top-3 focus:z-50 focus:rounded-xl focus:bg-primary focus:px-4 focus:py-2 focus:text-primary-foreground"
      >
        {t('app.skipToContent')}
      </a>

      <header className="sticky top-0 z-30 border-b bg-card print:hidden">
        <div className="mx-auto flex max-w-5xl items-center gap-2 px-4 py-2">
          <Logo to={paths.student.dashboard} />

          <nav aria-label={t('nav.main')} className="ml-4 hidden items-center gap-1 md:flex">
            {studentNav.map((item) => (
              <NavLink
                key={item.id}
                to={item.to}
                end={item.end}
                className={({ isActive }) =>
                  cn(
                    'inline-flex min-h-11 items-center gap-2 rounded-xl px-3 text-sm font-semibold hover:bg-muted',
                    isActive ? 'bg-primary-soft text-primary-text' : 'text-foreground',
                  )
                }
              >
                <item.icon className="size-4" aria-hidden="true" />
                {t(item.labelKey)}
              </NavLink>
            ))}
          </nav>

          <div className="ml-auto flex items-center gap-1">
            <div className="hidden sm:block">
              <LanguageToggle />
            </div>
            <ThemeToggle />
            <UserMenu compact />
          </div>
        </div>
      </header>

      <main id="main" className="mx-auto max-w-5xl px-4 py-5 print:max-w-none print:p-0">
        <Outlet />
      </main>

      <nav aria-label={t('nav.main')} className="fixed inset-x-0 bottom-0 z-30 border-t bg-card pb-[env(safe-area-inset-bottom)] md:hidden print:hidden">
        <ul className="mx-auto flex max-w-md">
          {studentNav.map((item) => (
            <li key={item.id} className="flex-1">
              <NavLink
                to={item.to}
                end={item.end}
                className={({ isActive }) =>
                  cn(
                    'flex min-h-14 flex-col items-center justify-center gap-0.5 text-xs font-semibold',
                    isActive ? 'text-primary-text' : 'text-muted-foreground',
                  )
                }
              >
                {({ isActive }) => (
                  <>
                    <span
                      aria-hidden="true"
                      className={cn('flex h-7 w-12 items-center justify-center rounded-full', isActive && 'bg-primary-soft')}
                    >
                      <item.icon className="size-5" />
                    </span>
                    {t(item.labelKey)}
                  </>
                )}
              </NavLink>
            </li>
          ))}
        </ul>
      </nav>
    </div>
  );
}
