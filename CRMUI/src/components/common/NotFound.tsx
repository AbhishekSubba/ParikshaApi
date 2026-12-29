import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Compass } from 'lucide-react';
import { homePathFor } from '@/app/guards';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/hooks/useAuth';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';

export function NotFound() {
  const { t } = useTranslation();
  const { user } = useAuth();
  useDocumentTitle(t('common.notFoundTitle'));

  return (
    <main id="main" className="mx-auto flex min-h-[70vh] max-w-md flex-col items-center justify-center gap-4 px-4 py-16 text-center">
      <span aria-hidden="true" className="flex size-14 items-center justify-center rounded-full bg-primary-soft text-primary-text">
        <Compass className="size-7" />
      </span>
      <h1 className="text-2xl font-bold">{t('common.notFoundTitle')}</h1>
      <p className="text-sm text-muted-foreground">{t('common.notFoundMessage')}</p>
      <Button asChild>
        <Link to={user ? homePathFor(user.role) : '/'}>{t('common.goHome')}</Link>
      </Button>
    </main>
  );
}
