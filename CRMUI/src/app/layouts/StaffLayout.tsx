import { useEffect, useState } from 'react';
import { NavLink, Outlet, useLocation } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Menu } from 'lucide-react';
import { LanguageToggle } from '@/components/common/LanguageToggle';
import { Logo } from '@/components/common/Logo';
import { ThemeToggle } from '@/components/common/ThemeToggle';
import { Button } from '@/components/ui/button';
import { Sheet, SheetContent, SheetDescription, SheetTitle } from '@/components/ui/sheet';
import { useAuth } from '@/hooks/useAuth';
import { cn } from '@/lib/cn';
import { homePathFor } from '../guards';
import { staffNavFor } from '../nav';
import { UserMenu } from './UserMenu';

function SidebarNav({ onNavigate }: { onNavigate?: () => void }) {
  const { t } = useTranslation();
  const { user } = useAuth();
  if (!user) return null;

  return (
    <nav aria-label={t('nav.main')} className="flex flex-col gap-5">
      {staffNavFor(user.role).map((section) => (
        <div key={section.id}>
          <p className="px-3 pb-1 text-xs font-bold uppercase tracking-wide text-muted-foreground">{t(section.labelKey)}</p>
          <ul className="space-y-0.5">
            {section.items.map((item) => (
              <li key={item.id}>
                <NavLink
                  to={item.to}
                  end={item.end}
                  onClick={onNavigate}
                  className={({ isActive }) =>
                    cn(
                      'flex min-h-11 items-center gap-3 rounded-xl px-3 text-sm font-semibold hover:bg-muted',
                      isActive ? 'bg-primary-soft text-primary-text' : 'text-foreground',
                    )
                  }
                >
                  <item.icon className="size-4 shrink-0" aria-hidden="true" />
                  {t(item.labelKey)}
                </NavLink>
              </li>
            ))}
          </ul>
        </div>
      ))}
    </nav>
  );
}

/**
 * The staff shell for admin, teacher, counsellor and accounts.
 * Desktop first: a fixed sidebar from 1024px up. Below that the sidebar opens from a menu button.
 */
export function StaffLayout() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const location = useLocation();
  const [menuOpen, setMenuOpen] = useState(false);

  // Close the drawer whenever the route changes, for example after browser Back.
  useEffect(() => {
    setMenuOpen(false);
  }, [location.pathname]);

  return (
    <div className="min-h-dvh lg:grid lg:grid-cols-[16rem_1fr]">
      <a
        href="#main"
        className="sr-only focus:not-sr-only focus:fixed focus:left-3 focus:top-3 focus:z-50 focus:rounded-xl focus:bg-primary focus:px-4 focus:py-2 focus:text-primary-foreground"
      >
        {t('app.skipToContent')}
      </a>

      <aside className="sticky top-0 hidden h-dvh flex-col gap-5 overflow-y-auto border-r bg-card p-3 lg:flex">
        <Logo to={user ? homePathFor(user.role) : '/'} className="px-2" />
        <SidebarNav />
      </aside>

      <div className="min-w-0">
        <header className="sticky top-0 z-30 flex items-center gap-2 border-b bg-card px-3 py-2">
          <Button variant="ghost" size="icon" className="lg:hidden" onClick={() => setMenuOpen(true)} aria-label={t('nav.openMenu')}>
            <Menu className="size-5" aria-hidden="true" />
          </Button>
          <Logo to={user ? homePathFor(user.role) : '/'} className="lg:hidden" />
          <div className="ml-auto flex items-center gap-1">
            <LanguageToggle />
            <ThemeToggle />
            <UserMenu className="pl-1" />
          </div>
        </header>

        <main id="main" className="mx-auto max-w-7xl p-4 sm:p-6">
          <Outlet />
        </main>
      </div>

      <Sheet open={menuOpen} onOpenChange={setMenuOpen}>
        <SheetContent side="left" className="p-3">
          <SheetTitle className="sr-only">{t('nav.main')}</SheetTitle>
          <SheetDescription className="sr-only">{t('nav.main')}</SheetDescription>
          <Logo to={user ? homePathFor(user.role) : '/'} className="px-2" />
          <SidebarNav onNavigate={() => setMenuOpen(false)} />
        </SheetContent>
      </Sheet>
    </div>
  );
}
