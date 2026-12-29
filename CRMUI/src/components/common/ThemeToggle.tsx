import { useTranslation } from 'react-i18next';
import { Moon, Sun } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { useTheme } from '@/hooks/useTheme';

export function ThemeToggle() {
  const { t } = useTranslation();
  const { resolved, toggle } = useTheme();
  const label = resolved === 'dark' ? t('common.theme.light') : t('common.theme.dark');

  return (
    <Button variant="ghost" size="icon" onClick={toggle} aria-label={label} title={label}>
      {resolved === 'dark' ? <Sun className="size-5" aria-hidden="true" /> : <Moon className="size-5" aria-hidden="true" />}
    </Button>
  );
}
