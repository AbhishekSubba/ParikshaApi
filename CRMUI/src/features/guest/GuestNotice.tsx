import { Link, useLocation } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { LogIn } from 'lucide-react';
import { paths } from '@/app/paths';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { cn } from '@/lib/cn';
import { useAuth } from '@/hooks/useAuth';
import { useGuest } from './queries';

/** Tells a visitor how many papers are left without signing in, and asks for sign-in when there are none. Nothing for someone signed in. */
export function GuestNotice({ className }: { className?: string }) {
  const { t } = useTranslation();
  const { user } = useAuth();
  const location = useLocation();
  const guest = useGuest();
  if (user || !guest.data) return null;
  const left = Math.max(0, guest.data.limit - guest.data.used);

  return (
    <Card role="status" className={cn('flex flex-wrap items-center justify-between gap-3 p-4 print:hidden', className)}>
      <div className="min-w-0 flex-1 basis-60">
        <p className="font-bold">{left > 0 ? t('guest.left', { count: left, limit: guest.data.limit }) : t('guest.noneLeft', { limit: guest.data.limit })}</p>
        <p className="text-sm text-muted-foreground">{t(left > 0 ? 'guest.leftText' : 'guest.noneLeftText')}</p>
      </div>
      <Button asChild variant={left > 0 ? 'secondary' : 'primary'}>
        <Link to={paths.login} state={{ from: location.pathname + location.search }}>
          <LogIn aria-hidden="true" />
          {t('guest.signIn')}
        </Link>
      </Button>
    </Card>
  );
}
