import { useTranslation } from 'react-i18next';
import { Languages } from 'lucide-react';
import { languages, type Language } from '@/i18n';
import { STORAGE_KEYS } from '@/config/constants';
import { writeString } from '@/lib/storage';

export function LanguageToggle() {
  const { t, i18n } = useTranslation();

  function change(code: Language): void {
    void i18n.changeLanguage(code);
    writeString(STORAGE_KEYS.language, code);
    document.documentElement.lang = code;
  }

  return (
    <label className="relative inline-flex min-h-11 items-center">
      <span className="sr-only">{t('common.language')}</span>
      <Languages className="pointer-events-none absolute left-3 size-4 text-muted-foreground" aria-hidden="true" />
      <select
        value={i18n.language}
        onChange={(event) => change(event.target.value === 'hi' ? 'hi' : 'en')}
        className="min-h-11 appearance-none rounded-xl border border-input bg-card py-2 pl-9 pr-3 text-sm font-semibold text-foreground"
      >
        {languages.map((language) => (
          <option key={language.code} value={language.code}>
            {language.label}
          </option>
        ))}
      </select>
    </label>
  );
}
