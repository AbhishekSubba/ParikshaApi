import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { LogOut } from 'lucide-react';
import { Avatar } from '@/components/ui/avatar';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/hooks/useAuth';
import { cn } from '@/lib/cn';
import { paths } from '../paths';

export interface UserMenuProps {
  /** Hide the name and role text, for tight spaces such as a phone top bar. */
  compact?: boolean;
  className?: string;
}

/** Who is signed in, plus the sign-out button. */
export function UserMenu({ compact = false, className }: UserMenuProps) {
  const { t } = useTranslation();
  const { user, signOut } = useAuth();
  const navigate = useNavigate();

  if (!user) return null;

  function handleSignOut(): void {
    signOut();
    navigate(paths.login, { replace: true });
  }

  return (
    <div className={cn('flex items-center gap-2', className)}>
      <Avatar name={user.name} />
      {compact ? null : (
        <div className="hidden min-w-0 leading-tight sm:block">
          <p className="truncate text-sm font-semibold">{user.name}</p>
          {user.roleLabel ? <p className="truncate text-xs text-muted-foreground">{user.roleLabel}</p> : null}
        </div>
      )}
      <Button variant="ghost" size="icon" onClick={handleSignOut} aria-label={t('common.signOut')} title={t('common.signOut')}>
        <LogOut className="size-5" aria-hidden="true" />
      </Button>
    </div>
  );
}
